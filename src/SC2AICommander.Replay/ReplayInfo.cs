namespace SC2AICommander.Replay;

/// <summary>Build independent replay metadata.</summary>
public sealed class ReplayInfo
{
    internal ReplayInfo(
        int baseBuild,
        int protocolBuild,
        string mapTitle,
        string? mapFileName,
        long gameLoops,
        GameSpeed gameSpeed,
        TimeSpan realTime,
        DateTime? playedAtUtc,
        IReadOnlyList<ReplayPlayer> players,
        IReadOnlyList<CacheHandle> cacheHandles)
    {
        BaseBuild = baseBuild;
        ProtocolBuild = protocolBuild;
        MapTitle = mapTitle;
        MapFileName = mapFileName;
        GameLoops = gameLoops;
        GameSpeed = gameSpeed;
        RealTime = realTime;
        PlayedAtUtc = playedAtUtc;
        Players = players;
        CacheHandles = cacheHandles;
    }

    public int BaseBuild { get; }

    public int ProtocolBuild { get; }

    public string MapTitle { get; }

    public string? MapFileName { get; }

    public long GameLoops { get; }

    public GameSpeed GameSpeed { get; }

    public TimeSpan RealTime { get; }

    public DateTime? PlayedAtUtc { get; }

    public IReadOnlyList<ReplayPlayer> Players { get; }

    public IReadOnlyList<CacheHandle> CacheHandles { get; }
}
