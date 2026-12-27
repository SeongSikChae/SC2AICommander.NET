namespace SC2AICommander.Api;

/// <summary>SC2 could not be launched.</summary>
public sealed class Sc2LaunchException : Exception
{
    internal Sc2LaunchException(
        Sc2LaunchFailure failure, string message, IReadOnlyList<int>? installedBuilds = null, int? exitCode = null)
        : base(message)
    {
        Failure = failure;
        InstalledBuilds = installedBuilds ?? [];
        ExitCode = exitCode;
    }

    public Sc2LaunchFailure Failure { get; }

    /// <summary>
    /// All installed build numbers in ascending order for <see cref="Sc2LaunchFailure.BuildNotInstalled"/>,
    /// otherwise empty.
    /// </summary>
    public IReadOnlyList<int> InstalledBuilds { get; }

    /// <summary>The SC2 exit code for <see cref="Sc2LaunchFailure.ExitedBeforeReady"/>, otherwise null.</summary>
    public int? ExitCode { get; }
}
