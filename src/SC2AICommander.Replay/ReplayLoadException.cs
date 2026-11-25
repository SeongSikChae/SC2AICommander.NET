namespace SC2AICommander.Replay;

/// <summary>The replay is corrupted or its build is not supported.</summary>
public sealed class ReplayLoadException : Exception
{
    public ReplayLoadException(ReplayLoadFailure failure, int? baseBuild, string message, Exception innerException)
        : base(message, innerException)
    {
        Failure = failure;
        BaseBuild = baseBuild;
    }

    public ReplayLoadFailure Failure { get; }

    public int? BaseBuild { get; }
}
