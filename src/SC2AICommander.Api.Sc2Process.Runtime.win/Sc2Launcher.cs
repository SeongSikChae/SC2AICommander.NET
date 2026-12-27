using System.Diagnostics;
using System.Globalization;

namespace SC2AICommander.Api;

/// <summary>Launches SC2, from checking the arguments to seeing that it is ready.</summary>
internal static class Sc2Launcher
{
    private static readonly TimeSpan ReadyPollDelay = TimeSpan.FromMilliseconds(100);

    public static async Task<ISc2Process> LaunchAsync(
        Sc2LaunchOptions options, Sc2LaunchEnvironment environment, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        if (options.BaseBuild is <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), options.BaseBuild, "BaseBuild must be greater than zero.");
        }

        if (options.ReadyTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options), options.ReadyTimeout, "ReadyTimeout must be greater than zero.");
        }

        var installation = await Sc2Installation
            .FindAsync(options.InstallFolder, environment.DocumentsFolder, ThrowIfStopped)
            .ConfigureAwait(false);
        var builds = installation.InstalledBuilds;
        var baseBuild = options.BaseBuild ?? (builds.Count > 0 ? builds[^1] : 0);
        var executable = installation.FindExecutable(baseBuild)
            ?? throw new Sc2LaunchException(
                Sc2LaunchFailure.BuildNotInstalled,
                options.BaseBuild is null ? "No SC2 build is installed." : $"Build {baseBuild} is not installed.",
                installedBuilds: builds);

        var sc2 = Start(executable, installation.SupportFolder, baseBuild, environment, ThrowIfStopped);
        try
        {
            sc2.AssignToJob();
            if (await WaitUntilReadyAsync(sc2, options.ReadyTimeout, clock, ThrowIfStopped, cancellationToken)
                    .ConfigureAwait(false))
            {
                return sc2;
            }
        }
        catch
        {
            await sc2.CleanUpAsync().ConfigureAwait(false);
            throw;
        }

        var exitCode = await sc2.CleanUpAsync().ConfigureAwait(false);
        throw new Sc2LaunchException(
            Sc2LaunchFailure.ExitedBeforeReady,
            $"SC2 ended with exit code {exitCode} before it was ready.",
            exitCode: exitCode);

        void ThrowIfStopped()
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (clock.Elapsed >= options.ReadyTimeout)
            {
                throw new Sc2LaunchException(
                    Sc2LaunchFailure.ReadyTimeout, $"SC2 was not ready within {options.ReadyTimeout}.");
            }
        }
    }

    private static WindowsSc2Process Start(
        string executable,
        string workingFolder,
        int baseBuild,
        Sc2LaunchEnvironment environment,
        Action throwIfStopped)
    {
        var port = Sc2PortReservations.Reserve(environment.NextPortCandidate);
        try
        {
            throwIfStopped();
            var start = new ProcessStartInfo(executable)
            {
                WorkingDirectory = workingFolder,
                UseShellExecute = false,
                ArgumentList =
                {
                    "-listen", "127.0.0.1",
                    "-port", port.ToString(CultureInfo.InvariantCulture),
                    "-displayMode", "0",
                },
            };
            var process = Process.Start(start)
                ?? throw new InvalidOperationException($"'{executable}' did not start a process.");
            return new WindowsSc2Process(process, port, baseBuild, environment);
        }
        catch
        {
            Sc2PortReservations.Release(port);
            throw;
        }
    }

    /// <summary>True when SC2 answered a ping, false when it ended first.</summary>
    private static async Task<bool> WaitUntilReadyAsync(
        WindowsSc2Process sc2,
        TimeSpan readyTimeout,
        Stopwatch clock,
        Action throwIfStopped,
        CancellationToken cancellationToken)
    {
        while (!sc2.HasExited)
        {
            throwIfStopped();
            if (sc2.IsListeningOnApiPort())
            {
                try
                {
                    if (await sc2.AttemptAsync(
                                Sc2ApiConnection.PingAsync, readyTimeout - clock.Elapsed, cancellationToken)
                            .ConfigureAwait(false))
                    {
                        return true;
                    }
                }
                catch (Exception e) when (Sc2ApiConnection.IsConnectionFailure(e))
                {
                    // Not answering yet. The checks at the top of the loop decide whether to go on.
                }
            }

            await Task.Delay(ReadyPollDelay).ConfigureAwait(false);
        }

        return false;
    }
}
