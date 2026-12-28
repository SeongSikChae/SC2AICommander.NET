using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2GameArgumentTests
{
    [TestMethod]
    [Timeout(60_000)]
    [DataRow("our race", (int)Race.NoRace, DisplayName = "(1) our race NoRace")]
    [DataRow("our race", 99, DisplayName = "(2) our race 99")]
    [DataRow("opponent race", (int)Race.NoRace, DisplayName = "(3) built-in AI race NoRace")]
    [DataRow("opponent race", 99, DisplayName = "(4) built-in AI race 99")]
    [DataRow("difficulty", 0, DisplayName = "(5) difficulty 0")]
    [DataRow("difficulty", 99, DisplayName = "(6) difficulty 99")]
    [DataRow("build", 0, DisplayName = "(7) build 0")]
    [DataRow("build", 99, DisplayName = "(8) build 99")]
    [DataRow("first race", (int)Race.NoRace, DisplayName = "(9) first bot NoRace")]
    [DataRow("first race", 99, DisplayName = "(10) first bot 99")]
    [DataRow("second race", (int)Race.NoRace, DisplayName = "(11) second bot NoRace")]
    [DataRow("second race", 99, DisplayName = "(12) second bot 99")]
    [DataRow("ladder race", (int)Race.NoRace, DisplayName = "(13) ladder NoRace")]
    [DataRow("ladder race", 99, DisplayName = "(14) ladder 99")]
    public async Task UndefinedRaceDifficultyOrBuildIsRejected(string argument, int value)
    {
        Race RaceFor(string name) => name == argument ? (Race)value : Race.Terran;

        await AssertRejectedAsync((first, second) => argument switch
        {
            "first race" or "second race" => Sc2Game.CreateBotMatchAsync(
                first, second, Settings,
                new() { Race = RaceFor("first race") },
                new() { Race = RaceFor("second race") }),
            "ladder race" => Sc2Game.JoinLadderAsync(first, Ladder, new() { Race = RaceFor("ladder race") }),
            _ => Sc2Game.CreateAgainstComputerAsync(
                first, Settings,
                new() { Race = RaceFor("our race") },
                new()
                {
                    Race = RaceFor("opponent race"),
                    Difficulty = argument == "difficulty" ? (Difficulty)value : Difficulty.VeryEasy,
                    Build = argument == "build" ? (AIBuild)value : AIBuild.Rush,
                }),
        });
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("computer", 0, DisplayName = "(1) built-in AI game, 0")]
    [DataRow("computer", -1, DisplayName = "(2) built-in AI game, -1")]
    [DataRow("first", 0, DisplayName = "(3) first bot, 0")]
    [DataRow("first", -1, DisplayName = "(4) first bot, -1")]
    [DataRow("second", 0, DisplayName = "(5) second bot, 0")]
    [DataRow("second", -1, DisplayName = "(6) second bot, -1")]
    [DataRow("ladder", 0, DisplayName = "(7) ladder, 0")]
    [DataRow("ladder", -1, DisplayName = "(8) ladder, -1")]
    public async Task NonPositiveStepSizeIsRejected(string side, int stepSize)
    {
        Sc2PlayerOptions Player(string name) =>
            name == side ? new() { Race = Race.Terran, StepSize = stepSize } : new() { Race = Race.Terran };

        await AssertRejectedAsync((first, second) => side switch
        {
            "first" or "second" => Sc2Game.CreateBotMatchAsync(
                first, second, Settings, Player("first"), Player("second")),
            "ladder" => Sc2Game.JoinLadderAsync(first, Ladder, Player("ladder")),
            _ => Sc2Game.CreateAgainstComputerAsync(
                first, Settings, Player("computer"),
                new() { Race = Race.Terran, Difficulty = Difficulty.VeryEasy }),
        });
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false, 0, DisplayName = "(1) bot match, 0")]
    [DataRow(false, -2, DisplayName = "(2) bot match, -2 ms")]
    [DataRow(false, -1000, DisplayName = "(3) bot match, -1 s")]
    [DataRow(true, 0, DisplayName = "(4) ladder, 0")]
    [DataRow(true, -2, DisplayName = "(5) ladder, -2 ms")]
    [DataRow(true, -1000, DisplayName = "(6) ladder, -1 s")]
    public async Task NonPositiveOpponentTimeoutIsRejected(bool ladder, int milliseconds)
    {
        var timeout = TimeSpan.FromMilliseconds(milliseconds);
        var player = new Sc2PlayerOptions { Race = Race.Terran };

        await AssertRejectedAsync((first, second) => ladder
            ? Sc2Game.JoinLadderAsync(first, Ladder, player, timeout)
            : Sc2Game.CreateBotMatchAsync(first, second, Settings, player, player, timeout));
    }

    private static Sc2GameSettings Settings => new() { MapPath = "Somewhere.SC2Map" };

    private static Sc2LadderArguments Ladder =>
        Sc2LadderArguments.Parse(["--GamePort", "5677", "--StartPort", "5690"]);

    // The call gets two connected clients, and nothing but their pings reaches the servers.
    private static async Task AssertRejectedAsync(Func<Sc2Client, Sc2Client, Task> call)
    {
        using var firstServer = new FakeGameServer();
        using var secondServer = new FakeGameServer();
        using var first = await firstServer.ConnectAsync();
        using var second = await secondServer.ConnectAsync();

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() => call(first, second));
        await Task.Delay(500);

        foreach (var server in new[] { firstServer, secondServer })
        {
            Assert.HasCount(1, server.Requests);
            Assert.AreEqual(Request.RequestOneofCase.Ping, server.Requests[0].Message.RequestCase);
        }
    }
}
