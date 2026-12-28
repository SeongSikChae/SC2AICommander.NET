namespace SC2AICommander.Api;

/// <summary>A <see cref="Sc2Game"/> operation failed.</summary>
public sealed class Sc2GameException : Exception
{
    internal Sc2GameException(Sc2GameFailure failure, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Failure = failure;
    }

    public Sc2GameFailure Failure { get; }
}
