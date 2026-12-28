using System.Diagnostics;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveRealtimeTests
{
    private const uint CommandCenter = 18;
    private const uint SupplyDepot = 19;
    private const uint Worker = 45;

    private const int Move = 16;
    private const int BuildSupplyDepot = 319;
    private const int TrainWorker = 524;

    // The lists of an observation that SC2 fills in one observation only.
    private static readonly (string Kind, Func<ResponseObservation, IEnumerable<object>> Items)[] OneTimeLists =
    [
        ("actions", o => o.Actions),
        ("action_errors", o => o.ActionErrors),
        ("chat", o => o.Chat),
        ("dead_units", o => (o.Observation.RawData?.Event?.DeadUnits ?? []).Cast<object>()),
        ("alerts", o => o.Observation.Alerts.Cast<object>()),
    ];

    [TestMethod]
    [Timeout(300_000)]
    public async Task RealtimeAdvanceKeepsTheEventsOfEveryObservation()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var client = player.Client;
        var game = await LiveGame.CreateAsync(player, realtime: true, stepSize: 672);
        await game.AdvanceAsync();
        var causeEventsAsync = await PrepareEventsAsync(game);

        var mark = player.Sent.Count;
        var advance = game.AdvanceAsync();
        await causeEventsAsync();
        var second = await advance;
        AssertGathered(second, player.Sent.Observations(mark), eachKind: true);

        var tags = (await LiveGame.OwnUnitsAsync(client)).Select(unit => unit.Tag).ToList();
        mark = player.Sent.Count;
        advance = game.AdvanceAsync();
        await LiveGame.ChatAsync(client, "leaving");
        await LiveGame.KillAsync(client, tags);
        var third = await advance;

        Assert.IsNotEmpty(third.PlayerResult);
        AssertGathered(third, player.Sent.Observations(mark), eachKind: false);
        Assert.IsNotEmpty(third.Chat);
    }

    [TestMethod]
    [Timeout(300_000)]
    public async Task RealtimeAdvanceAfterACanceledOneKeepsItsEvents()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player, realtime: true, stepSize: 672);
        await game.AdvanceAsync();
        var causeEventsAsync = await PrepareEventsAsync(game);

        var mark = player.Sent.Count;
        using var cancellation = new CancellationTokenSource();
        var canceled = game.AdvanceAsync(cancellation.Token);
        await causeEventsAsync();
        // The advance waits about 30 seconds for its loop, so it is still running when everything has come.
        await WaitForEveryKindAsync(player.Sent, mark, TimeSpan.FromSeconds(25));
        Assert.IsFalse(canceled.IsCompleted);
        await cancellation.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => canceled);

        var next = await game.AdvanceAsync();
        AssertGathered(next, player.Sent.Observations(mark), eachKind: true);

        mark = player.Sent.Count;
        var after = await game.AdvanceAsync();
        AssertGathered(after, player.Sent.Observations(mark), eachKind: false);
    }

    [TestMethod]
    [Timeout(300_000)]
    public async Task RealtimeAdvanceReturnsTheResultWhenTheGameEndsWhileWaiting()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player, realtime: true, stepSize: 10000);

        var advance = game.AdvanceAsync();
        await Task.Delay(TimeSpan.FromSeconds(2));
        Assert.IsFalse(advance.IsCompleted);
        await LiveGame.KillOwnUnitsAsync(player.Client);
        var observation = await advance.WaitAsync(TimeSpan.FromSeconds(30));

        Console.WriteLine($"loop={observation.Observation.GameLoop}");
        Assert.HasCount(2, observation.PlayerResult);
        Assert.HasCount(2, game.Results!);
    }

    [TestMethod]
    [Timeout(300_000)]
    public async Task RealtimeAdvanceContinuesAfterCancel()
    {
        using var live = LiveSc2.Begin();
        using var player = await LivePlayer.StartAsync(live);
        var game = await LiveGame.CreateAsync(player, realtime: true, stepSize: 224);

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await Assert.ThrowsAsync<OperationCanceledException>(() => game.AdvanceAsync(cancellation.Token));
        var mark = player.Sent.Count;
        var second = await game.AdvanceAsync();
        var expected = LiveGame.FirstLoopAtLeast(player.Sent.Observations(mark), 224);
        await LiveGame.KillOwnUnitsAsync(player.Client);
        var third = await game.AdvanceAsync();

        Assert.AreEqual(expected, second.Observation.GameLoop);
        Assert.IsNotEmpty(third.PlayerResult);
    }

    // Prepares a game for one round of commands that brings something into each of the lists, and returns that round.
    private static async Task<Func<Task>> PrepareEventsAsync(Sc2Game game)
    {
        var client = game.Client;
        var units = (await LiveGame.ObserveAsync(client)).Observation.RawData.Units;
        var workers = units.Where(unit => unit.Alliance == Alliance.Self && unit.UnitType == Worker).Take(2).ToArray();
        var main = units.Single(unit => unit.Alliance == Alliance.Self && unit.UnitType == CommandCenter);
        var minerals = units
            .Where(unit => unit.Alliance == Alliance.Neutral
                && Math.Abs(unit.Pos.X - main.Pos.X) < 12 && Math.Abs(unit.Pos.Y - main.Pos.Y) < 12)
            .ToArray();
        var awayX = main.Pos.X > minerals.Average(unit => unit.Pos.X) ? 1 : -1;
        var awayY = main.Pos.Y > minerals.Average(unit => unit.Pos.Y) ? 1 : -1;
        Point2D Away(float distance) =>
            new() { X = main.Pos.X + (awayX * distance), Y = main.Pos.Y + (awayY * distance) };
        await LiveGame.DebugAsync(client, new DebugCommand { GameState = DebugGameState.FastBuild });

        return async () =>
        {
            await LiveGame.ChatAsync(client, "building");
            await CommandAsync(client, Move, workers[0].Tag, Away(10));
            await CommandAsync(client, BuildSupplyDepot, workers[0].Tag, Away(6), queued: true);
            await LiveGame.DebugAsync(client, new DebugCommand
            {
                CreateUnit = new DebugCreateUnit
                {
                    UnitType = SupplyDepot, Owner = (int)game.PlayerId, Pos = Away(6), Quantity = 1,
                },
            });
            await LiveGame.KillAsync(client, [workers[1].Tag]);
            await CommandAsync(client, TrainWorker, main.Tag);
        };
    }

    // Waits until the observations after the mark have something in every one of the lists.
    private static async Task WaitForEveryKindAsync(SentRequests sent, int mark, TimeSpan limit)
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            var observations = sent.Observations(mark);
            var missing = OneTimeLists
                .Where(list => !observations.SelectMany(list.Items).Any())
                .Select(list => list.Kind)
                .ToArray();
            if (missing.Length == 0)
            {
                Console.WriteLine($"every kind after {clock.Elapsed.TotalSeconds:F1} s");
                return;
            }

            if (clock.Elapsed >= limit)
            {
                Assert.Fail($"Not observed within {limit.TotalSeconds} s: {string.Join(", ", missing)}");
            }

            await Task.Delay(100);
        }
    }

    private static Task<Response> CommandAsync(
        Sc2Client client, int ability, ulong unit, Point2D? target = null, bool queued = false)
    {
        var command = new ActionRawUnitCommand { AbilityId = ability, UnitTags = { unit }, QueueCommand = queued };
        if (target is not null)
        {
            command.TargetWorldSpacePos = target;
        }

        return LiveGame.ActAsync(
            client, new SC2APIProtocol.Action { ActionRaw = new ActionRaw { UnitCommand = command } });
    }

    // What an advance returns holds what its observations brought, in the order they came.
    private static void AssertGathered(
        ResponseObservation returned, IReadOnlyList<ResponseObservation> observations, bool eachKind)
    {
        Console.WriteLine($"observations: {observations.Count}");
        foreach (var (kind, items) in OneTimeLists)
        {
            var all = observations.SelectMany(items).ToArray();
            var beforeLast = observations.SkipLast(1).SelectMany(items).Count();
            Console.WriteLine($"{kind}: {all.Length}, {beforeLast} before the last observation");
            CollectionAssert.AreEqual(all, items(returned).ToArray(), kind);
            if (eachKind)
            {
                Assert.IsGreaterThan(0, beforeLast, kind);
            }
        }
    }
}
