using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveLeaveTests
{
    [TestMethod]
    [Timeout(240_000)]
    [DataRow(false, DisplayName = "(1) during the game")]
    [DataRow(true, DisplayName = "(2) after the results")]
    public async Task LeaveReturnsSc2ToLaunched(bool afterTheResults)
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player);
        await game.AdvanceAsync();
        if (afterTheResults)
        {
            await LiveGame.KillOwnUnitsAsync(player.Client);
            await LiveGame.PlayToResultsAsync(game);
        }

        await game.LeaveAsync();
        Assert.AreEqual(Status.Launched, player.Client.Status);
        var next = await LiveGame.CreateAsync(player);
        var observation = await next.AdvanceAsync();

        Assert.AreEqual(4u, observation.Observation.GameLoop);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task LeaveBeforeTheEndHasNoResults()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player);
        await LiveGame.AdvanceAsync(game, 2);

        await game.LeaveAsync();

        Assert.IsNull(game.Results);
        Assert.IsNull(game.Result);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task LeftGameDoesNotTouchTheNewGame()
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var player = await LivePlayer.StartAsync(live);
        var first = await LiveGame.CreateAsync(player);
        await first.AdvanceAsync();
        await first.LeaveAsync();
        var second = await LiveGame.CreateAsync(player, stepSize: 4);
        var mark = player.Sent.Count;

        await AssertLeftAsync(() => first.AdvanceAsync());
        await AssertLeftAsync(() => first.SaveReplayAsync(folder.Of("x.SC2Replay")));

        Assert.IsEmpty(player.Sent.Since(mark));
        Assert.AreEqual(4u, (await second.AdvanceAsync()).Observation.GameLoop);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task LeavingAgainDoesNothing()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var first = await LiveGame.CreateAsync(player);
        await first.LeaveAsync();
        await first.LeaveAsync();
        var second = await LiveGame.CreateAsync(player);
        await first.LeaveAsync();

        var observation = await second.AdvanceAsync();

        Assert.HasCount(1, player.Sent.Of(RequestCase.LeaveGame));
        Assert.AreEqual(4u, observation.Observation.GameLoop);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task LeaveRejectedBySc2IsSentAgain()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player);
        await player.Client.SendAsync(new Request { Quit = new RequestQuit() });

        for (var i = 0; i < 2; i++)
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => game.LeaveAsync());
            Console.WriteLine($"{exception.Failure} {string.Join(" | ", exception.Errors)}");
            Assert.AreEqual(Sc2ClientFailure.RequestFailed, exception.Failure);
        }

        Assert.HasCount(2, player.Sent.Of(RequestCase.LeaveGame));
    }

    [TestMethod]
    [Timeout(240_000)]
    [DataRow(false, DisplayName = "(1) canceled")]
    [DataRow(true, DisplayName = "(2) timed out")]
    public async Task SentLeaveThatWasCanceledOrTimedOutCountsAsLeft(bool timesOut)
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var player = await LivePlayer.StartAsync(
            live, relayed: true, timesOut ? TimeSpan.FromSeconds(40) : null);
        var relay = player.Relay!;
        var game = await LiveGame.CreateAsync(player);
        var hold = relay.HoldAnswer(RequestCase.LeaveGame);
        using var cancellation = new CancellationTokenSource();

        var leave = game.LeaveAsync(cancellation.Token);
        await hold.Arrived;
        if (timesOut)
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => leave);
            Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
        }
        else
        {
            await cancellation.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() => leave);
        }

        hold.Release();
        int[] Sent() =>
        [
            relay.Count(RequestCase.Step), relay.Count(RequestCase.Observation),
            relay.Count(RequestCase.SaveReplay), relay.Count(RequestCase.LeaveGame),
        ];
        async Task UseTheOldGameAsync()
        {
            var before = Sent();
            await game.LeaveAsync();
            await AssertLeftAsync(() => game.AdvanceAsync());
            await AssertLeftAsync(() => game.SaveReplayAsync(folder.Of("x.SC2Replay")));
            CollectionAssert.AreEqual(before, Sent());
        }

        await UseTheOldGameAsync();
        var next = await LiveGame.CreateAsync(player);
        await UseTheOldGameAsync();

        Assert.AreEqual(4u, (await next.AdvanceAsync()).Observation.GameLoop);
    }

    [TestMethod]
    [Timeout(240_000)]
    [DataRow(false, DisplayName = "(1) canceled before")]
    [DataRow(true, DisplayName = "(2) timed out in the queue")]
    public async Task UnsentLeaveKeepsTheGame(bool timesOut)
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var player = await LivePlayer.StartAsync(
            live, relayed: true, timesOut ? TimeSpan.FromSeconds(30) : null);
        var relay = player.Relay!;
        var game = await LiveGame.CreateAsync(player);

        if (timesOut)
        {
            var hold = relay.HoldAnswer(RequestCase.Ping);
            var ping = player.Client.SendAsync(new Request { Ping = new RequestPing() }, Timeout.InfiniteTimeSpan);
            await hold.Arrived;
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => game.LeaveAsync());
            Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
            hold.Release();
            await ping;
        }
        else
        {
            await Assert.ThrowsAsync<OperationCanceledException>(
                () => game.LeaveAsync(new CancellationToken(canceled: true)));
        }

        Assert.AreEqual(0, relay.Count(RequestCase.LeaveGame));
        await game.AdvanceAsync();
        Assert.AreEqual(1, relay.Count(RequestCase.Step));
        await game.SaveReplayAsync(folder.Of("x.SC2Replay"));
        Assert.AreEqual(1, relay.Count(RequestCase.SaveReplay));
        await game.LeaveAsync();
        Assert.AreEqual(1, relay.Count(RequestCase.LeaveGame));
        Assert.AreEqual(Status.Launched, player.Client.Status);
    }

    private static async Task AssertLeftAsync(Func<Task> call)
    {
        var exception = await Assert.ThrowsExactlyAsync<Sc2GameException>(call);
        Assert.AreEqual(Sc2GameFailure.GameLeft, exception.Failure);
    }
}
