namespace SC2AICommander.Replay;

/// <summary>The map file is corrupted or its format is not supported.</summary>
public sealed class MapLoadException : Exception
{
    public MapLoadException(MapLoadFailure failure, int? formatVersion, string message, Exception? innerException)
        : base(message, innerException)
    {
        Failure = failure;
        FormatVersion = formatVersion;
    }

    public MapLoadFailure Failure { get; }

    /// <summary>The <c>MapInfo</c> version when the format is not supported, otherwise null.</summary>
    public int? FormatVersion { get; }
}
