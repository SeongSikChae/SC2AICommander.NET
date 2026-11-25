using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class ReplayEventTests
{
    [TestMethod]
    public void RealReplayEventCounts()
    {
        using var reader = ReplayReader.Open(RealReplay.Path);

        var game = reader.ReadGameEvents().ToList();
        var tracker = reader.ReadTrackerEvents().ToList();
        var message = reader.ReadMessageEvents().ToList();

        Assert.HasCount(165025, game);
        Assert.HasCount(2162, tracker);
        Assert.HasCount(5, message);

        Assert.AreEqual(ReplayEventKind.Tracker, tracker[0].Kind);
        Assert.AreEqual("NNet.Replay.Tracker.SPlayerSetupEvent", tracker[0].Name);
        Assert.AreEqual(0L, tracker[0].GameLoop);
        Assert.IsTrue(tracker.All(e => e.UserId is null));
        Assert.IsTrue(game.All(e => e.UserId is not null && e.Kind == ReplayEventKind.Game));
        Assert.IsTrue(message.All(e => e.UserId is not null && e.Kind == ReplayEventKind.Message));
        Assert.IsTrue(game.Zip(game.Skip(1)).All(p => p.First.GameLoop <= p.Second.GameLoop));
    }

    [TestMethod]
    public void FirstEventSurvivesLaterCorruption()
    {
        byte[] corrupted = RealReplay.Rebuild((name, data) =>
        {
            if (name != RealReplay.TrackerEvents || data is null)
            {
                return data;
            }

            // Keep the first 48 bytes (the first two events are 24 and 22 bytes) and break the rest.
            var copy = (byte[])data.Clone();
            Array.Fill(copy, (byte)0xFF, 48, copy.Length - 48);
            return copy;
        });

        using var reader = ReplayReader.Open(new MemoryStream(corrupted));
        var first = reader.ReadTrackerEvents().First();
        var name = first.Name;
        var loop = first.GameLoop;

        Assert.AreEqual("NNet.Replay.Tracker.SPlayerSetupEvent", name);
        Assert.AreEqual(0L, loop);

        // The first event must stay valid after the stream moves on, and the corruption is real.
        using var enumerator = reader.ReadTrackerEvents().GetEnumerator();
        Assert.IsTrue(enumerator.MoveNext());
        var firstAgain = enumerator.Current;
        Assert.IsTrue(enumerator.MoveNext());
        Assert.AreEqual(name, firstAgain.Name);
        Assert.AreEqual(loop, firstAgain.GameLoop);
        Assert.Throws<ReplayLoadException>(() => reader.ReadTrackerEvents().Count());
    }

    [TestMethod]
    public void MissingTrackerFileIsEmpty()
    {
        byte[] bytes = RealReplay.Rebuild((name, data) => name == RealReplay.TrackerEvents ? null : data);

        using var reader = ReplayReader.Open(new MemoryStream(bytes));

        Assert.IsTrue(reader.CanReadTrackerEvents);
        Assert.AreEqual(0, reader.ReadTrackerEvents().Count());
    }
}
