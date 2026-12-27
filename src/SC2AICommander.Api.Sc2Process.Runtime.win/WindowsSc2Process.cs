using System.Diagnostics;
using System.Net;

namespace SC2AICommander.Api;

/// <summary>One started SC2 process: talking to it, stopping it and cleaning up after it.</summary>
internal sealed class WindowsSc2Process : ISc2Process
{
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan QuitRetryDelay = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan ListenerPollDelay = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan LongestAttempt = TimeSpan.FromDays(1);

    private readonly Process _process;
    private readonly Sc2LaunchEnvironment _environment;
    private readonly Task _exit;
    private readonly Lock _stopGate = new();
    private Task<Sc2StopResult>? _stop;

    /// <summary>
    /// Takes over a started process and the reservation of its port. <see cref="CleanUpAsync"/> releases both.
    /// </summary>
    public WindowsSc2Process(Process process, int port, int baseBuild, Sc2LaunchEnvironment environment)
    {
        _process = process;
        _environment = environment;
        _exit = process.WaitForExitAsync();
        Port = port;
        ProcessId = process.Id;
        BaseBuild = baseBuild;
    }

    public int Port { get; }

    public int ProcessId { get; }

    public int BaseBuild { get; }

    /// <summary>True as soon as SC2 is ending. Only <see cref="CleanUpAsync"/> waits until it is gone.</summary>
    public bool HasExited => _process.HasExited;

    /// <summary>Makes this SC2 end when this program ends.</summary>
    public void AssignToJob() => Sc2JobObject.Assign(_process);

    /// <summary>True when this SC2, not some other program, is listening on the API port.</summary>
    public bool IsListeningOnApiPort() => _environment.ReadTcpListeners().Any(
        row => row.ProcessId == ProcessId && row.Port == Port && row.Address.Equals(IPAddress.Loopback));

    /// <summary>
    /// Runs one connection attempt, canceled when the caller cancels, the remaining time passes or SC2 ends.
    /// </summary>
    public async Task<bool> AttemptAsync(
        Func<int, CancellationToken, Task<bool>> attempt, TimeSpan remaining, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(TimeSpan.FromTicks(Math.Clamp(remaining.Ticks, 0, LongestAttempt.Ticks)));
        var running = attempt(Port, linked.Token);
        if (await Task.WhenAny(running, _exit).ConfigureAwait(false) != running)
        {
            await linked.CancelAsync().ConfigureAwait(false);
        }

        return await running.ConfigureAwait(false);
    }

    public Task<Sc2StopResult> StopAsync()
    {
        lock (_stopGate)
        {
            return _stop ??= StopOnceAsync();
        }
    }

    /// <summary>
    /// Kills SC2 when it has not ended, waits until it is gone and listens nowhere, then releases the port and
    /// the process handle. Returns the exit code.
    /// </summary>
    public async Task<int> CleanUpAsync()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill();
            }

            // HasExited and WaitForExitAsync report the end while the process still owns its listeners.
            _process.WaitForExit();
            while (_environment.ReadTcpListeners().Any(row => row.ProcessId == ProcessId))
            {
                await Task.Delay(ListenerPollDelay).ConfigureAwait(false);
            }

            return _process.ExitCode;
        }
        finally
        {
            Sc2PortReservations.Release(Port);
            _process.Dispose();
        }
    }

    private async Task<Sc2StopResult> StopOnceAsync()
    {
        var clock = Stopwatch.StartNew();
        if (_process.HasExited)
        {
            await CleanUpAsync().ConfigureAwait(false);
            return Sc2StopResult.Exited;
        }

        var quitAnswered = false;
        while (!_process.HasExited && clock.Elapsed < StopTimeout)
        {
            if (!quitAnswered && IsListeningOnApiPort())
            {
                try
                {
                    quitAnswered = await AttemptAsync(
                            Sc2ApiConnection.QuitAsync, StopTimeout - clock.Elapsed, CancellationToken.None)
                        .ConfigureAwait(false);
                }
                catch (Exception e) when (Sc2ApiConnection.IsConnectionFailure(e))
                {
                    // Another connection is attached or SC2 is ending. Try again until the time is up.
                }
            }

            var remaining = StopTimeout - clock.Elapsed;
            if (remaining > TimeSpan.Zero)
            {
                var delay = remaining < QuitRetryDelay ? remaining : QuitRetryDelay;
                await Task.WhenAny(_exit, Task.Delay(delay)).ConfigureAwait(false);
            }
        }

        var result = _process.HasExited ? Sc2StopResult.Exited : Sc2StopResult.Killed;
        await CleanUpAsync().ConfigureAwait(false);
        return result;
    }
}
