using System.Diagnostics;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveWaitTests
{
    [TestMethod]
    [Timeout(240_000)]
    [DataRow(0, DisplayName = "(1) create_game")]
    [DataRow(1, DisplayName = "(2) join_game against the computer")]
    [DataRow(2, DisplayName = "(3) join_game of a bot match")]
    [DataRow(3, DisplayName = "(4) join_game of a ladder")]
    [DataRow(4, DisplayName = "(5) step")]
    [DataRow(5, DisplayName = "(6) observation in step mode")]
    [DataRow(6, DisplayName = "(7) observation in realtime")]
    [DataRow(7, DisplayName = "(8) save_replay")]
    [DataRow(8, DisplayName = "(9) leave_game")]
    public async Task CancelEndsTheWaitForAnAnswer(int waiting)
    {
        using var live = LiveSc2.Begin();
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        var sc2 = await live.StartAsync();
        if (waiting == 3)
        {
            await LiveGame.CreateLadderGameAsync(sc2.Port);
        }

        using var player = await LivePlayer.ConnectAsync(sc2, relayed: true);
        var relay = player.Relay!;

        // The request of the other side of a match, when there is one, is at its relay as well.
        async Task AssertCanceledAsync(RelayHold hold, Func<Task> call, RelayHold? other = null)
        {
            var pending = call();
            await hold.Arrived;
            await (other?.Arrived ?? Task.CompletedTask);
            Assert.IsFalse(pending.IsCompleted);
            var clock = Stopwatch.StartNew();
            await cancellation.CancelAsync();
            await Assert.ThrowsAsync<OperationCanceledException>(() => pending);
            Console.WriteLine(clock.Elapsed);
            Assert.IsLessThan(TimeSpan.FromSeconds(1), clock.Elapsed);
            hold.Release();
        }

        switch (waiting)
        {
            case 0:
                await AssertCanceledAsync(
                    relay.HoldAnswer(RequestCase.CreateGame),
                    () => LiveGame.CreateAsync(player, cancellationToken: token));
                break;
            case 1:
                await AssertCanceledAsync(
                    relay.HoldAnswer(RequestCase.JoinGame),
                    () => LiveGame.CreateAsync(player, cancellationToken: token));
                break;
            case 2:
                using (var other = await LivePlayer.StartAsync(live, relayed: true))
                {
                    var first = relay.HoldAnswer(RequestCase.JoinGame);
                    var second = other.Relay!.HoldRequest(RequestCase.JoinGame);
                    await AssertCanceledAsync(
                        second,
                        () => LiveGame.CreateBotMatchAsync(player, other, cancellationToken: token),
                        first);
                }

                break;
            case 3:
                await AssertCanceledAsync(
                    relay.HoldAnswer(RequestCase.JoinGame),
                    () => LiveGame.JoinLadderAsync(player, LiveGame.FreeStartPort(), cancellationToken: token));
                break;
            default:
                var game = await LiveGame.CreateAsync(player, realtime: waiting == 6);
                using (var folder = new TempFolder())
                {
                    var (kind, call) = waiting switch
                    {
                        4 => (RequestCase.Step, (Func<Task>)(() => game.AdvanceAsync(token))),
                        5 or 6 => (RequestCase.Observation, () => game.AdvanceAsync(token)),
                        7 => (RequestCase.SaveReplay, () => game.SaveReplayAsync(folder.Of("x.SC2Replay"), token)),
                        _ => (RequestCase.LeaveGame, () => game.LeaveAsync(token)),
                    };
                    await AssertCanceledAsync(relay.HoldAnswer(kind), call);
                }

                break;
        }
    }

    [TestMethod]
    [Timeout(240_000)]
    [DataRow(0, DisplayName = "(1) no such map")]
    [DataRow(1, DisplayName = "(2) the first loses its connection")]
    [DataRow(2, DisplayName = "(3) the second loses its connection")]
    public async Task FailureOfOneSideEndsTheBotMatch(int cause)
    {
        using var live = LiveSc2.Begin();
        using var folder = new TempFolder();
        using var one = await LivePlayer.StartAsync(live, relayed: cause != 0);
        using var two = await LivePlayer.StartAsync(live, relayed: cause != 0);
        if (cause != 0)
        {
            (cause == 1 ? one : two).Relay!.DropAt(RequestCase.JoinGame);
        }

        var clock = Stopwatch.StartNew();
        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => Sc2Game.CreateBotMatchAsync(
            one.Client,
            two.Client,
            new() { MapPath = cause == 0 ? folder.Of("None.SC2Map") : LiveGame.Map },
            LiveGame.Player(),
            LiveGame.Player(),
            TimeSpan.FromSeconds(60)));

        Console.WriteLine($"{exception.Failure} {clock.Elapsed} {string.Join(" | ", exception.Errors)}");
        Assert.IsLessThan(TimeSpan.FromSeconds(10), clock.Elapsed);
        if (cause == 0)
        {
            Assert.AreEqual(Sc2ClientFailure.RequestFailed, exception.Failure);
            Assert.StartsWith("InvalidMapPath", exception.Errors[0]);
        }
        else
        {
            Assert.AreEqual(Sc2ClientFailure.ConnectionLost, exception.Failure);
        }
    }

    [TestMethod]
    [Timeout(240_000)]
    [DataRow(0, 10, DisplayName = "(1) bot match join after a late create_game")]
    [DataRow(1, 120, DisplayName = "(2) bot match join")]
    [DataRow(2, 10, DisplayName = "(3) bot match advance")]
    [DataRow(3, 120, DisplayName = "(4) bot match observation")]
    [DataRow(4, 10, DisplayName = "(5) ladder join")]
    [DataRow(5, 120, DisplayName = "(6) ladder advance")]
    public async Task OpponentTimeoutCountsFromTheCall(int waiting, int clientSeconds)
    {
        var limit = TimeSpan.FromSeconds(40);
        var clientLimit = TimeSpan.FromSeconds(clientSeconds);
        using var live = LiveSc2.Begin();
        TimeSpan elapsed;

        if (waiting is 0 or 1)
        {
            using var one = await LivePlayer.StartAsync(live, relayed: true, clientLimit);
            using var two = await LivePlayer.StartAsync(live, relayed: true, clientLimit);
            var created = waiting == 0 ? one.Relay!.HoldAnswer(RequestCase.CreateGame) : null;
            two.Relay!.HoldRequest(RequestCase.JoinGame);
            elapsed = await MeasureTimeoutAsync(async () =>
            {
                var match = LiveGame.CreateBotMatchAsync(one, two, opponentTimeout: limit);
                if (created is not null)
                {
                    await Task.Delay(TimeSpan.FromSeconds(20));
                    created.Release();
                }

                await match;
            });
            Assert.AreEqual(1, one.Relay!.Count(RequestCase.JoinGame));
        }
        else if (waiting is 2 or 3)
        {
            using var one = await LivePlayer.StartAsync(live, relayed: true, clientLimit);
            using var two = await LivePlayer.StartAsync(live, timeout: clientLimit);
            var (first, second) = await LiveGame.CreateBotMatchAsync(one, two, opponentTimeout: limit);
            var observation = waiting == 3 ? one.Relay!.HoldAnswer(RequestCase.Observation) : null;
            elapsed = await MeasureTimeoutAsync(async () =>
            {
                var advance = first.AdvanceAsync();
                if (observation is not null)
                {
                    await Task.Delay(TimeSpan.FromSeconds(20));
                    await second.AdvanceAsync();
                    await observation.Arrived;
                }

                await advance;
            });
        }
        else if (waiting == 4)
        {
            var sc2 = await live.StartAsync();
            await LiveGame.CreateLadderGameAsync(sc2.Port);
            using var player = await LivePlayer.ConnectAsync(sc2, timeout: clientLimit);
            elapsed = await MeasureTimeoutAsync(
                () => LiveGame.JoinLadderAsync(player, LiveGame.FreeStartPort(), opponentTimeout: limit));
        }
        else
        {
            var firstSc2 = await live.StartAsync();
            var secondSc2 = await live.StartAsync();
            await LiveGame.CreateLadderGameAsync(firstSc2.Port);
            using var one = await LivePlayer.ConnectAsync(firstSc2, timeout: clientLimit);
            using var two = await LivePlayer.ConnectAsync(secondSc2, timeout: clientLimit);
            var (first, _) = await LiveGame.JoinLadderGameAsync(one, two, opponentTimeout: limit);
            elapsed = await MeasureTimeoutAsync(() => first.AdvanceAsync());
        }

        Console.WriteLine(elapsed);
        Assert.IsGreaterThanOrEqualTo(limit, elapsed);
        Assert.IsLessThan(TimeSpan.FromSeconds(45), elapsed);
    }

    [TestMethod]
    [Timeout(300_000)]
    [DataRow(0, DisplayName = "(1) bot match join")]
    [DataRow(1, DisplayName = "(2) bot match advance")]
    [DataRow(2, DisplayName = "(3) ladder join")]
    [DataRow(3, DisplayName = "(4) ladder advance")]
    public async Task DefaultLimitsForBotMatchAndLadder(int waiting)
    {
        var clientLimit = TimeSpan.FromSeconds(10);
        var late = TimeSpan.FromSeconds(135);
        using var live = LiveSc2.Begin();
        var firstSc2 = await live.StartAsync();
        var secondSc2 = await live.StartAsync();
        if (waiting >= 2)
        {
            await LiveGame.CreateLadderGameAsync(firstSc2.Port);
        }

        using var one = await LivePlayer.ConnectAsync(firstSc2, relayed: true, clientLimit);
        using var two = await LivePlayer.ConnectAsync(secondSc2, relayed: true, clientLimit);

        // The answer to the call is held back and let go after a time.
        async Task<TimeSpan> ReleaseLateAsync(RelayHold hold, Func<Task> call) => await LiveGame.MeasureAsync(async () =>
        {
            var pending = call();
            await hold.Arrived;
            await Task.WhenAny(pending, Task.Delay(late));
            Assert.IsFalse(pending.IsCompleted);
            hold.Release();
            await pending;
        });

        switch (waiting)
        {
            case 0:
                two.Relay!.HoldRequest(RequestCase.JoinGame);
                AssertDefaultLimit(await MeasureTimeoutAsync(() => LiveGame.CreateBotMatchAsync(one, two)));
                break;
            case 1:
                var (match, _) = await LiveGame.CreateBotMatchAsync(one, two);
                AssertDefaultLimit(await MeasureTimeoutAsync(() => match.AdvanceAsync()));
                break;
            case 2:
                var startPort = LiveGame.FreeStartPort();
                Sc2Game? joined = null;
                var elapsed = await ReleaseLateAsync(
                    one.Relay!.HoldAnswer(RequestCase.JoinGame),
                    async () =>
                    {
                        var first = LiveGame.JoinLadderAsync(one, startPort);
                        await LiveGame.JoinLadderAsync(two, startPort);
                        joined = await first;
                    });
                Console.WriteLine(elapsed);
                Assert.IsNotNull(joined);
                break;
            default:
                var (ladder, opponent) = await LiveGame.JoinLadderGameAsync(one, two);
                uint? loop = null;
                var waited = await ReleaseLateAsync(
                    one.Relay!.HoldAnswer(RequestCase.Step),
                    async () =>
                    {
                        var first = ladder.AdvanceAsync();
                        await opponent.AdvanceAsync();
                        loop = (await first).Observation.GameLoop;
                    });
                Console.WriteLine($"{waited} loop={loop}");
                Assert.IsNotNull(loop);
                break;
        }
    }

    private static void AssertDefaultLimit(TimeSpan elapsed)
    {
        Console.WriteLine(elapsed);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(120), elapsed);
        Assert.IsLessThan(TimeSpan.FromSeconds(125), elapsed);
    }

    private static Task<TimeSpan> MeasureTimeoutAsync(Func<Task> call) => LiveGame.MeasureAsync(async () =>
    {
        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(call);
        Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
    });
}
