using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class RaceNameTests
{
    [TestMethod]
    public void NormalizesKnownNames()
    {
        (string Text, Race Race)[] cases =
        [
            ("Terran", Race.Terran),
            ("Zerg", Race.Zerg),
            ("Protoss", Race.Protoss),
            ("Random", Race.Random),
            ("테란", Race.Terran),
            ("저그", Race.Zerg),
            ("프로토스", Race.Protoss),
            ("무작위", Race.Random),
        ];

        var players = Read(cases.Select(c => c.Text).ToArray());

        for (var i = 0; i < cases.Length; i++)
        {
            Assert.AreEqual(cases[i].Race, players[i].Race, cases[i].Text);
            Assert.AreEqual(cases[i].Text, players[i].RaceText);
        }
    }

    [TestMethod]
    public void UnknownNameKeepsText()
    {
        var players = Read(["Terrano"]);

        Assert.AreEqual(Race.Unknown, players[0].Race);
        Assert.AreEqual("Terrano", players[0].RaceText);
    }

    [TestMethod]
    public void IgnoresCaseAndSurroundingSpaces()
    {
        var players = Read([" zerg ", "PROTOSS"]);

        Assert.AreEqual(Race.Zerg, players[0].Race);
        Assert.AreEqual(Race.Protoss, players[1].Race);
        Assert.AreEqual(" zerg ", players[0].RaceText);
    }

    private static IReadOnlyList<ReplayPlayer> Read(string[] raceTexts)
    {
        var bytes = SyntheticReplay.Build(
            97563,
            97563,
            details => SyntheticReplay.SetPlayers(
                details,
                raceTexts.Select((t, i) => new SyntheticPlayer($"P{i}", t, 2, i, 1)).ToArray()),
            _ => { });

        using var reader = ReplayReader.Open(new MemoryStream(bytes));
        return reader.Info.Players;
    }
}
