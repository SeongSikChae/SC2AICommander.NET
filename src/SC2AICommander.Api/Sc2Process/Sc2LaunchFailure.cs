namespace SC2AICommander.Api;

/// <summary>Why SC2 could not be launched.</summary>
public enum Sc2LaunchFailure
{
    /// <summary>No install folder was found.</summary>
    InstallationNotFound = 0,

    /// <summary>The build to launch is not installed.</summary>
    BuildNotInstalled = 1,

    /// <summary>SC2 ended before it answered the API.</summary>
    ExitedBeforeReady = 2,

    /// <summary>SC2 was not ready within the timeout.</summary>
    ReadyTimeout = 3,
}
