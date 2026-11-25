namespace SC2AICommander.Replay;

/// <summary>The requested event stream cannot be decoded for the replay build.</summary>
public sealed class ReplayEventsUnavailableException : InvalidOperationException
{
    public ReplayEventsUnavailableException(ReplayEventKind kind, int baseBuild)
        : base($"{kind} events cannot be read for build {baseBuild}.")
    {
        Kind = kind;
        BaseBuild = baseBuild;
    }

    public ReplayEventKind Kind { get; }

    public int BaseBuild { get; }
}
