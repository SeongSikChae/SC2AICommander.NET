using System.Diagnostics;
using SC2AICommander.Api;
using SC2AICommander.Core;
using SC2APIProtocol;

namespace SC2AICommander.Observations.Tests.Live;

/// <summary>Follows a real game. Runs only when <c>SC2_LIVE_TESTS</c> is <c>1</c>, and ends only its own SC2.</summary>
[TestClass]
[DoNotParallelize]
public sealed class GameStateLiveTests
{
    private const int CommandCenter = 18;
    private const int Scv = 45;
    private const int Marine = 48;
    private const int Observer = 82;

    [TestMethod]
    [Timeout(600_000)]
    public async Task StatesFollowAGameAndMatchTheScreen()
    {
        if (Environment.GetEnvironmentVariable("SC2_LIVE_TESTS") != "1")
        {
            Assert.Inconclusive("Set SC2_LIVE_TESTS=1 to run the tests that launch SC2.");
        }

        var running = Process.GetProcessesByName("SC2_x64");
        Array.ForEach(running, process => process.Dispose());
        Assert.IsEmpty(running, "SC2 is already running.");

        var sc2 = await Sc2Process.StartAsync();
        try
        {
            using var client = await Sc2Client.ConnectAsync("127.0.0.1", sc2.Port);
            await FollowAsync(client, sc2.ProcessId);
        }
        finally
        {
            await sc2.StopAsync();
        }
    }

    private static async Task FollowAsync(Sc2Client client, int processId)
    {
        var game = await Sc2Game.CreateAgainstComputerAsync(
            client,
            new() { MapPath = Path.Combine(AppContext.BaseDirectory, "TestData", "Maps", "AcropolisLE.SC2Map") },
            new() { Race = Race.Terran, StepSize = 8 },
            new() { Race = Race.Terran, Difficulty = Difficulty.VeryEasy });
        var info = (await client.SendAsync(new Request { GameInfo = new RequestGameInfo() })).GameInfo;
        var builder = new GameStateBuilder(info, game.PlayerId);
        var first = (await client.SendAsync(new Request { Observation = new RequestObservation() })).Observation;
        var state = builder.Apply(first);

        await CreateUnitsAsync(client, state, game.PlayerId, info);

        var judged = 0;
        for (var i = 0; i < 38; i++)
        {
            var observation = await game.AdvanceAsync();
            state = builder.Apply(observation);

            var cloaked = observation.Observation.RawData.Units
                .Where(unit => unit.Alliance == Alliance.Enemy && unit.UnitType == Observer
                    && unit.Cloak == CloakState.Cloaked)
                .Select(unit => (uint)unit.Tag)
                .ToList();
            if (cloaked.Count == 0)
            {
                continue;
            }

            var listed = cloaked.Count(tag => state.EnemyUnits.Any(unit => unit.Tag == tag));
            Console.WriteLine($"observation loop={state.GameLoop} cloaked={cloaked.Count} listed={listed}");
            Assert.AreEqual(cloaked.Count, listed);
            judged++;
        }

        Assert.IsGreaterThan(0, judged, "No observation had a cloaked enemy observer.");

        // The window shows the last loop once it has been drawn.
        await Task.Delay(TimeSpan.FromSeconds(3));
        WriteAndCheckStateNumbers(state);

        using var process = Process.GetProcessById(processId);
        var capture = Path.Combine(AppContext.BaseDirectory, "game-state-screen.png");
        var drawn = WindowCapture.Save(process.MainWindowHandle, capture);
        Console.WriteLine($"capture {capture}");
        Assert.IsTrue(drawn, "The capture is black.");
    }

    // An enemy observer seven cells from the command center towards the enemy, and three marines seven cells beside it.
    private static async Task CreateUnitsAsync(
        Sc2Client client, GameState state, uint playerId, ResponseGameInfo info)
    {
        var home = state.OwnUnits.Single(unit => unit.Type == CommandCenter).Position!.Value;
        var enemy = state.Map.EnemyStartLocations[0];
        var length = Math.Sqrt(Math.Pow(enemy.X - home.X, 2) + Math.Pow(enemy.Y - home.Y, 2));
        var (dx, dy) = ((enemy.X - home.X) / length, (enemy.Y - home.Y) / length);
        var opponent = info.PlayerInfo.Single(player => player.PlayerId != playerId).PlayerId;

        DebugCommand Create(int type, uint owner, double x, double y, uint quantity) => new()
        {
            CreateUnit = new DebugCreateUnit
            {
                UnitType = (uint)type,
                Owner = (int)owner,
                Pos = new Point2D { X = (float)x, Y = (float)y },
                Quantity = quantity,
            },
        };

        await client.SendAsync(new Request
        {
            Debug = new RequestDebug
            {
                Debug =
                {
                    Create(Observer, opponent, home.X + (7 * dx), home.Y + (7 * dy), 1),
                    Create(Marine, playerId, home.X - (7 * dy), home.Y + (7 * dx), 3),
                },
            },
        });
    }

    private static void WriteAndCheckStateNumbers(GameState state)
    {
        var economy = state.Economy!;
        var workers = state.OwnUnits.Count(unit => unit.Type == Scv);
        var army = state.OwnUnits.Count(unit => unit.Type == Marine);
        Console.WriteLine(
            $"screen loop={state.GameLoop} minerals={economy.Minerals} vespene={economy.Vespene} "
            + $"supply={economy.SupplyUsed}/{economy.SupplyCap} workers={workers} army={army}");

        var home = state.OwnUnits.Single(unit => unit.Type == CommandCenter);
        Assert.AreEqual(workers, home.AssignedHarvesters);
        foreach (var number in new[] { economy.Minerals, economy.SupplyUsed, economy.SupplyCap, workers, army })
        {
            Assert.AreNotEqual(0, number);
        }
    }
}
