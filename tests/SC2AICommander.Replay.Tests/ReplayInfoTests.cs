using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class ReplayInfoTests
{
    [TestMethod]
    public void RealReplayMetadata()
    {
        using var reader = ReplayReader.Open(RealReplay.Path);
        var info = reader.Info;

        Assert.AreEqual("아크로폴리스 - 래더", info.MapTitle);
        Assert.AreEqual("AcropolisLE.SC2Map", info.MapFileName);
        Assert.AreEqual(44749L, info.GameLoops);
        Assert.AreEqual(GameSpeed.Faster, info.GameSpeed);
        Assert.AreEqual(1997.7, Math.Round(info.RealTime.TotalSeconds, 1));
        Assert.IsNotNull(info.PlayedAtUtc);
        Assert.AreEqual(new DateTime(2026, 8, 17), info.PlayedAtUtc.Value.Date);
        Assert.AreEqual(DateTimeKind.Utc, info.PlayedAtUtc.Value.Kind);

        Assert.HasCount(2, info.Players);
        AssertPlayer(info.Players[0], "로컬 플레이어", Race.Terran, PlayerResult.Victory, 0, PlayerControl.Human);
        AssertPlayer(info.Players[1], "인공지능 칸 (쉬움)", Race.Terran, PlayerResult.Defeat, 1, PlayerControl.Computer);
        Assert.AreEqual("테란", info.Players[0].RaceText);
        Assert.IsNull(info.Players[0].Mmr);
        Assert.IsNull(info.Players[1].Mmr);
    }

    [TestMethod]
    [DataRow(26490, false)]
    [DataRow(54518, true)]
    [DataRow(97563, true)]
    public void SyntheticBuildsKeepValues(int build, bool hasRatingField)
    {
        var bytes = SyntheticReplay.Build(
            build,
            build,
            details =>
            {
                SyntheticReplay.Set(details, "Title", System.Text.Encoding.UTF8.GetBytes($"맵{build}"));
                SyntheticReplay.Set(details, "GameSpeed", 3);
                SyntheticReplay.SetPlayers(
                    details,
                    new SyntheticPlayer("가", "Terran", 2, 0, 1),
                    new SyntheticPlayer("나", "Zerg", 3, 1, 2));
            },
            init => SyntheticReplay.SetLobby(
                init,
                [new SyntheticSlot(2, 0, 0), new SyntheticSlot(3, null, 0)],
                [3500]),
            gameLoops: 4000 + build);

        using var reader = ReplayReader.Open(new MemoryStream(bytes));
        var info = reader.Info;

        Assert.AreEqual(build, info.BaseBuild);
        Assert.AreEqual($"맵{build}", info.MapTitle);
        Assert.AreEqual(4000L + build, info.GameLoops);
        Assert.AreEqual(GameSpeed.Fast, info.GameSpeed);
        Assert.HasCount(2, info.Players);
        AssertPlayer(info.Players[0], "가", Race.Terran, PlayerResult.Victory, 0, PlayerControl.Human);
        AssertPlayer(info.Players[1], "나", Race.Zerg, PlayerResult.Defeat, 1, PlayerControl.Computer);

        // Build 26490 has no rating field; the later builds return the value that was put in.
        Assert.AreEqual(hasRatingField ? 3500 : null, info.Players[0].Mmr);
        Assert.IsNull(info.Players[1].Mmr);
    }

    [TestMethod]
    public void MmrPairsByLobbySlotOrder()
    {
        // Slot order is human(user 1), observer(user 2), human(user 0), computer; details has no slot numbers.
        var bytes = SyntheticReplay.Build(
            97563,
            97563,
            details => SyntheticReplay.SetPlayers(
                details,
                new SyntheticPlayer("A", "Terran", 2, 0, 1),
                new SyntheticPlayer("B", "Zerg", 2, 1, 2),
                new SyntheticPlayer("C", "Protoss", 3, 1, 2)),
            init => SyntheticReplay.SetLobby(
                init,
                [
                    new SyntheticSlot(2, 1, 0),
                    new SyntheticSlot(2, 2, 1),
                    new SyntheticSlot(2, 0, 0),
                    new SyntheticSlot(3, null, 0),
                ],
                [3000, 4000, 5000]));

        using var reader = ReplayReader.Open(new MemoryStream(bytes));
        var players = reader.Info.Players;

        Assert.AreEqual(4000, players[0].Mmr);
        Assert.AreEqual(3000, players[1].Mmr);
        Assert.IsNull(players[2].Mmr);
    }

    [TestMethod]
    public void MmrPairsByWorkingSetSlotId()
    {
        // Lobby slot 0 has id 1 (user 1) and slot 1 has id 0 (user 0); details player 0 has id 0, player 1 has id 1.
        var bytes = SyntheticReplay.Build(
            97563,
            97563,
            details => SyntheticReplay.SetPlayers(
                details,
                new SyntheticPlayer("A", "Terran", 2, 0, 1, WorkingSetSlotId: 0),
                new SyntheticPlayer("B", "Zerg", 2, 1, 2, WorkingSetSlotId: 1),
                new SyntheticPlayer("C", "Protoss", 3, 1, 2, WorkingSetSlotId: 2)),
            init => SyntheticReplay.SetLobby(
                init,
                [
                    new SyntheticSlot(2, 1, 0, WorkingSetSlotId: 1),
                    new SyntheticSlot(2, 0, 0, WorkingSetSlotId: 0),
                    new SyntheticSlot(3, null, 0, WorkingSetSlotId: 2),
                ],
                [3000, 4000]));

        using var reader = ReplayReader.Open(new MemoryStream(bytes));
        var players = reader.Info.Players;

        Assert.AreEqual(3000, players[0].Mmr);
        Assert.AreEqual(4000, players[1].Mmr);
        Assert.IsNull(players[2].Mmr);
    }

    [TestMethod]
    public void ResultTieAndUnknown()
    {
        var bytes = SyntheticReplay.Build(
            97563,
            97563,
            details => SyntheticReplay.SetPlayers(
                details,
                new SyntheticPlayer("A", "Terran", 2, 0, 3),
                new SyntheticPlayer("B", "Zerg", 2, 1, 0)),
            _ => { });

        using var reader = ReplayReader.Open(new MemoryStream(bytes));

        Assert.AreEqual(PlayerResult.Tie, reader.Info.Players[0].Result);
        Assert.AreEqual(PlayerResult.Unknown, reader.Info.Players[1].Result);
    }

    private static void AssertPlayer(ReplayPlayer player, string name, Race race, PlayerResult result, int team, PlayerControl control)
    {
        Assert.AreEqual(name, player.Name);
        Assert.AreEqual(race, player.Race);
        Assert.AreEqual(result, player.Result);
        Assert.AreEqual(team, player.TeamId);
        Assert.AreEqual(control, player.Control);
    }
}
