using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class EventAvailabilityTests
{
    [TestMethod]
    [DataRow(23260, false, false, false)]
    [DataRow(24944, true, false, true)]
    [DataRow(26490, true, true, true)]
    public void FlagsByBuild(int build, bool game, bool tracker, bool message)
    {
        using var reader = Open(build, build);

        Assert.AreEqual(game, reader.CanReadGameEvents);
        Assert.AreEqual(tracker, reader.CanReadTrackerEvents);
        Assert.AreEqual(message, reader.CanReadMessageEvents);
    }

    [TestMethod]
    public void UnavailableEventsThrow()
    {
        using var reader = Open(23260, 23260);

        AssertUnavailable(reader, ReplayEventKind.Game, reader.ReadGameEvents);
        AssertUnavailable(reader, ReplayEventKind.Tracker, reader.ReadTrackerEvents);
        AssertUnavailable(reader, ReplayEventKind.Message, reader.ReadMessageEvents);
    }

    [TestMethod]
    public void MissingTrackerFileStillThrowsOnOldBuild()
    {
        // The synthetic replay has no event files at all, so the tracker file is missing.
        using var reader = Open(24944, 24944);

        AssertUnavailable(reader, ReplayEventKind.Tracker, reader.ReadTrackerEvents);
        Assert.AreEqual(0, reader.ReadGameEvents().Count());
    }

    [TestMethod]
    public void FallbackToOldProtocolDisablesTracker()
    {
        using var reader = Open(24944, 25000, BuildFallback.NearestLower);

        Assert.AreEqual(24944, reader.ProtocolBuild);
        Assert.AreEqual(25000, reader.BaseBuild);
        Assert.IsFalse(reader.CanReadTrackerEvents);
        AssertUnavailable(reader, ReplayEventKind.Tracker, reader.ReadTrackerEvents);
    }

    [TestMethod]
    public void LatestOnOldReplayDisablesGame()
    {
        using var reader = Open(Biz.Bizadm.S2Protocol.NET.Protocols.S2ProtocolRegistry.Latest.BaseBuild, 23000, BuildFallback.Latest);

        Assert.IsFalse(reader.CanReadGameEvents);
        Assert.IsFalse(reader.CanReadMessageEvents);
        AssertUnavailable(reader, ReplayEventKind.Game, reader.ReadGameEvents);
    }

    private static ReplayReader Open(int protocolBuild, int headerBaseBuild, BuildFallback fallback = BuildFallback.None)
    {
        var bytes = SyntheticReplay.Build(protocolBuild, headerBaseBuild, _ => { }, _ => { });
        return ReplayReader.Open(new MemoryStream(bytes), false, fallback);
    }

    private static void AssertUnavailable(ReplayReader reader, ReplayEventKind kind, Func<IEnumerable<ReplayEvent>> read)
    {
        // Thrown by the call itself, before anything is enumerated.
        var ex = Assert.Throws<ReplayEventsUnavailableException>(() => read());
        Assert.AreEqual(kind, ex.Kind);
        Assert.AreEqual(reader.BaseBuild, ex.BaseBuild);
    }
}
