using System.Diagnostics;
using Google.Protobuf;
using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;
using ResponseCase = SC2APIProtocol.Response.ResponseOneofCase;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveGameTests
{
    [TestMethod]
    [Timeout(420_000)]
    public async Task IdleBotLosesAndTheReplayHasTheSameResults()
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player, stepSize: 200);

        var last = await LiveGame.PlayToResultsAsync(game);
        var path = folder.Of("idle.SC2Replay");
        await game.SaveReplayAsync(path);
        var replay = ByteString.CopyFrom(await File.ReadAllBytesAsync(path));
        var info = await player.Client.SendAsync(
            new Request { ReplayInfo = new RequestReplayInfo { ReplayData = replay } });

        var results = game.Results!;
        Console.WriteLine($"loop={last.Observation.GameLoop} {string.Join(" ", results)}");
        Assert.HasCount(2, results);
        Assert.AreEqual(Result.Defeat, results.Single(result => result.PlayerId == game.PlayerId).Result);
        Assert.AreEqual(Result.Victory, results.Single(result => result.PlayerId != game.PlayerId).Result);
        Assert.AreEqual(Result.Defeat, game.Result);
        var fromReplay = info.ReplayInfo.PlayerInfo
            .Select(extra => (extra.PlayerInfo.PlayerId, extra.PlayerResult.Result))
            .Order()
            .ToArray();
        CollectionAssert.AreEqual(LiveGame.Pairs(results).ToArray(), fromReplay, info.ReplayInfo.ToString());
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task CreatedGameHasTheRequestedPlayers()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await Sc2Game.CreateAgainstComputerAsync(
            player.Client,
            new() { MapPath = LiveGame.Map },
            new() { Race = Race.Zerg },
            new() { Race = Race.Protoss, Difficulty = Difficulty.Hard, Build = AIBuild.Air });

        var info = (await player.Client.SendAsync(new Request { GameInfo = new RequestGameInfo() })).GameInfo;

        Console.WriteLine(string.Join(" ", info.PlayerInfo));
        Assert.HasCount(2, info.PlayerInfo);
        var participant = info.PlayerInfo.Single(p => p.Type == PlayerType.Participant);
        var computer = info.PlayerInfo.Single(p => p.Type == PlayerType.Computer);
        Assert.AreEqual(Race.Zerg, participant.RaceRequested);
        Assert.AreEqual(game.PlayerId, participant.PlayerId);
        Assert.AreEqual(Race.Protoss, computer.RaceRequested);
        Assert.AreEqual(Difficulty.Hard, computer.Difficulty);
    }

    [TestMethod]
    [Timeout(180_000)]
    [DataRow(true, DisplayName = "(1) absolute path")]
    [DataRow(false, DisplayName = "(2) relative to Maps")]
    public async Task MapPathIsAbsoluteOrRelativeToMaps(bool absolute)
    {
        const string Name = "AcropolisLE.SC2Map";
        using var live = LiveSc2.Begin();
        if (!File.Exists(Path.Combine(LiveSc2.InstallFolder(), "Maps", Name)))
        {
            Assert.Inconclusive($"The Maps folder of the installation has no {Name}.");
        }

        using var folder = new TempFolder();
        var map = Name;
        if (absolute)
        {
            map = folder.Of("Copied.SC2Map");
            File.Copy(LiveGame.Map, map);
        }

        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player, map: map);
        var info = (await player.Client.SendAsync(new Request { GameInfo = new RequestGameInfo() })).GameInfo;
        var observation = await game.AdvanceAsync();

        Assert.AreEqual(map.Replace('\\', '/'), info.LocalMapPath);
        Assert.AreEqual(4u, observation.Observation.GameLoop);

        // SC2 holds a map until it ends, and the copy can only be removed after that.
        using var process = Process.GetProcessById(player.Sc2.ProcessId);
        process.Kill();
        await process.WaitForExitAsync();
    }

    [TestMethod]
    [Timeout(180_000)]
    [DataRow(false, "InvalidMapPath", DisplayName = "(1) no file")]
    [DataRow(true, "LaunchError", DisplayName = "(2) empty file")]
    public async Task UnusableMapFailsWithTheSc2Error(bool exists, string error)
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        var map = folder.Of("Unusable.SC2Map");
        if (exists)
        {
            await File.WriteAllBytesAsync(map, []);
        }

        using var player = await LivePlayer.StartAsync(live);

        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => LiveGame.CreateAsync(player, map: map));

        Console.WriteLine(string.Join(" | ", exception.Errors));
        Assert.AreEqual(Sc2ClientFailure.RequestFailed, exception.Failure);
        Assert.StartsWith(error, exception.Errors[0]);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task StepModeAdvancesByTheStepSize()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player, stepSize: 7);

        var loops = await LiveGame.AdvanceAsync(game, 6);

        CollectionAssert.AreEqual(new uint[] { 7, 14, 21, 28, 35, 42 }, loops.ToArray(), string.Join(" ", loops));
    }

    [TestMethod]
    [Timeout(180_000)]
    [DataRow(false, DisplayName = "(1) the step is refused")]
    [DataRow(true, DisplayName = "(2) the client already knows")]
    public async Task AdvanceReturnsTheResultsAfterTheGameEndedBetweenAdvances(bool observed)
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player);
        await game.AdvanceAsync();
        await LiveGame.KillOwnUnitsAsync(player.Client);
        await player.Client.SendAsync(new Request { Step = new RequestStep { Count = 22 } });
        if (observed)
        {
            await LiveGame.ObserveAsync(player.Client);
            Assert.AreEqual(Status.Ended, player.Client.Status);
        }
        else
        {
            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        var mark = player.Sent.Count;
        var observation = await game.AdvanceAsync();

        Assert.HasCount(2, observation.PlayerResult);
        var steps = player.Sent.Of(RequestCase.Step, mark);
        if (observed)
        {
            Assert.IsEmpty(steps);
        }
        else
        {
            var head = steps.Single().Head;
            Console.WriteLine(head);
            Assert.Contains("outcome=RequestFailed", head);
            Assert.Contains("Game has already ended", head);
        }
    }

    [TestMethod]
    [Timeout(180_000)]
    [DataRow(false, 7, DisplayName = "(1) step mode")]
    [DataRow(true, 22, DisplayName = "(2) realtime")]
    public async Task OtherRequestsBetweenAdvancesKeepTheFlow(bool realtime, int stepSize)
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player, realtime, stepSize);
        var previous = 0u;

        async Task AdvanceAsync()
        {
            var mark = player.Sent.Count;
            var loop = (await game.AdvanceAsync()).Observation.GameLoop;
            var expected = realtime
                ? LiveGame.FirstLoopAtLeast(player.Sent.Observations(mark), previous + (uint)stepSize)
                : previous + (uint)stepSize;
            Assert.AreEqual(expected, loop);
            previous = loop;
        }

        for (var i = 0; i < 3; i++)
        {
            await AdvanceAsync();
            var observation = await player.Client.SendAsync(new Request { Observation = new RequestObservation() });
            var action = await LiveGame.ChatAsync(player.Client, $"between {i}");
            var info = await player.Client.SendAsync(new Request { GameInfo = new RequestGameInfo() });
            Assert.AreEqual(ResponseCase.Observation, observation.ResponseCase);
            Assert.AreEqual(ResponseCase.Action, action.ResponseCase);
            Assert.AreEqual(ResponseCase.GameInfo, info.ResponseCase);
            await AdvanceAsync();
        }
    }
}
