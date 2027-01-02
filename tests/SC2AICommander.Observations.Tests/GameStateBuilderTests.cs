using SC2AICommander.Core;
using SC2AICommander.Observations.Tests.TestData;
using SC2APIProtocol;

namespace SC2AICommander.Observations.Tests;

[TestClass]
public sealed class GameStateBuilderTests
{
    [TestMethod]
    public void EachObservationGivesItsOwnUnchangingState()
    {
        var builder = new GameStateBuilder(Messages.GameInfo(), Messages.Me);
        var first = Messages.Observation(
            10,
            Messages.Own(1, 18, 5.5f, 5.5f),
            Messages.Own(2, 45, 8.5f, 5.5f),
            Messages.Neutral(3, 341, 5, 10.5f)).InView((5, 5), (8, 5));
        first.Observation.PlayerCommon.Minerals = 50;
        var second = Messages.Observation(
            18,
            Messages.Own(1, 18, 5.5f, 5.5f),
            Messages.Enemy(4, 48, 20.5f, 20.5f)).InView((20, 20));
        second.Observation.PlayerCommon.Minerals = 90;
        second.Observation.RawData.Player.UpgradeIds.Add(15);
        var third = Messages.Observation(
            26,
            Messages.Own(5, 48, 9.5f, 9.5f),
            Messages.EnemySnapshot(6, 21, 22.5f, 22.5f)).Dead(2).InView((9, 9));
        third.Observation.PlayerCommon.Minerals = 30;
        third.Observation.RawData.Player.UpgradeIds.Add([15, 16]);
        var sameLoop = Messages.Observation(26, Messages.Own(1, 18, 5.5f, 5.5f)).InView((1, 1));

        var states = new List<(GameState State, string Text)>();
        foreach (var observation in new[] { first, second, third, sameLoop })
        {
            var state = builder.Apply(observation);

            Assert.AreEqual((int)observation.Observation.GameLoop, state.GameLoop);
            states.Add((state, StateDump.Of(state)));
        }

        foreach (var (state, text) in states)
        {
            Assert.AreEqual(text, StateDump.Of(state));
        }

        Assert.HasCount(4, states.Select(entry => entry.Text).Distinct());
    }

    [TestMethod]
    [DataRow("player_result")]
    [DataRow("earlier loop")]
    [DataRow("no observation")]
    [DataRow("no game_loop")]
    [DataRow("no player_common")]
    [DataRow("no score")]
    [DataRow("no score_details")]
    [DataRow("no raw_data")]
    [DataRow("no map_state")]
    [DataRow("no visibility")]
    [DataRow("no creep")]
    [DataRow("visibility size")]
    [DataRow("visibility bits")]
    [DataRow("visibility data")]
    [DataRow("creep size")]
    [DataRow("creep bits")]
    [DataRow("creep data")]
    public void RejectedObservationChangesNothing(string fault)
    {
        static ResponseObservation Base() => Messages.Observation(
            10,
            Messages.Own(1, 18, 5.5f, 5.5f),
            Messages.Own(2, 45, 8.5f, 5.5f),
            Messages.Enemy(3, 48, 20.5f, 20.5f)).InView((5, 5), (8, 5), (20, 20));

        // Unit 2 dies and unit 4 is new in it.
        var rejected = Messages.Observation(
            fault == "earlier loop" ? 5u : 14u,
            Messages.Own(1, 18, 5.5f, 5.5f),
            Messages.Own(4, 48, 9.5f, 9.5f)).Dead(2).InView((9, 9));
        Break(rejected, fault);

        var next = Messages.Observation(18, Messages.Own(1, 18, 5.5f, 5.5f)).InView((5, 5));

        var builder = new GameStateBuilder(Messages.GameInfo(), Messages.Me);
        var untouched = new GameStateBuilder(Messages.GameInfo(), Messages.Me);
        builder.Apply(Base());
        untouched.Apply(Base());

        Assert.ThrowsExactly<ArgumentException>(() => builder.Apply(rejected));

        Assert.AreEqual(StateDump.Of(untouched.Apply(next)), StateDump.Of(builder.Apply(next)));

        // Nor is the start location or an expansion taken from a rejected first observation.
        if (fault != "earlier loop")
        {
            var late = new GameStateBuilder(Messages.GameInfo(), Messages.Me);
            var fresh = new GameStateBuilder(Messages.GameInfo(), Messages.Me);
            Assert.ThrowsExactly<ArgumentException>(() => late.Apply(rejected));
            Assert.AreEqual(StateDump.Of(fresh.Apply(Base())), StateDump.Of(late.Apply(Base())));
        }
    }

    [TestMethod]
    [DataRow("one player")]
    [DataRow("three players")]
    [DataRow("no own number")]
    [DataRow("no start_raw")]
    [DataRow("no map_size")]
    [DataRow("no playable_area")]
    [DataRow("no pathing_grid")]
    [DataRow("no placement_grid")]
    [DataRow("no terrain_height")]
    [DataRow("pathing_grid size")]
    [DataRow("pathing_grid bits")]
    [DataRow("pathing_grid data")]
    [DataRow("placement_grid size")]
    [DataRow("placement_grid bits")]
    [DataRow("placement_grid data")]
    [DataRow("terrain_height size")]
    [DataRow("terrain_height bits")]
    [DataRow("terrain_height data")]
    public void InvalidGameInfoIsRejected(string fault)
    {
        var info = Messages.GameInfo();
        var start = info.StartRaw;
        switch (fault)
        {
            case "one player":
                info.PlayerInfo.RemoveAt(1);
                break;
            case "three players":
                info.PlayerInfo.Add(Messages.Player(3, Race.Protoss, null));
                break;
            case "no own number":
                info.PlayerInfo[0].PlayerId = 3;
                break;
            case "no start_raw":
                info.StartRaw = null;
                break;
            case "no map_size":
                start.MapSize = null;
                break;
            case "no playable_area":
                start.PlayableArea = null;
                break;
            case "no pathing_grid":
                start.PathingGrid = null;
                break;
            case "no placement_grid":
                start.PlacementGrid = null;
                break;
            case "no terrain_height":
                start.TerrainHeight = null;
                break;
            default:
                var grid = fault.Split(' ')[0] switch
                {
                    "pathing_grid" => start.PathingGrid,
                    "placement_grid" => start.PlacementGrid,
                    _ => start.TerrainHeight,
                };
                Break(grid, fault.Split(' ')[1]);
                break;
        }

        Assert.ThrowsExactly<ArgumentException>(() => new GameStateBuilder(info, Messages.Me));
    }

    [TestMethod]
    public void NullArgumentsAreRejected()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => new GameStateBuilder(null!, Messages.Me));
        var builder = new GameStateBuilder(Messages.GameInfo(), Messages.Me);
        Assert.ThrowsExactly<ArgumentNullException>(() => builder.Apply(null!));
    }

    private static void Break(ResponseObservation observation, string fault)
    {
        var current = observation.Observation;
        switch (fault)
        {
            case "player_result":
                observation.PlayerResult.Add(new PlayerResult { PlayerId = Messages.Me, Result = Result.Victory });
                break;
            case "earlier loop":
                break;
            case "no observation":
                observation.Observation = null;
                break;
            case "no game_loop":
                current.ClearGameLoop();
                break;
            case "no player_common":
                current.PlayerCommon = null;
                break;
            case "no score":
                current.Score = null;
                break;
            case "no score_details":
                current.Score.ScoreDetails = null;
                break;
            case "no raw_data":
                current.RawData = null;
                break;
            case "no map_state":
                current.RawData.MapState = null;
                break;
            case "no visibility":
                current.RawData.MapState.Visibility = null;
                break;
            case "no creep":
                current.RawData.MapState.Creep = null;
                break;
            default:
                var state = current.RawData.MapState;
                Break(fault.StartsWith("visibility", StringComparison.Ordinal) ? state.Visibility : state.Creep,
                    fault.Split(' ')[1]);
                break;
        }
    }

    private static void Break(ImageData grid, string fault)
    {
        switch (fault)
        {
            case "size":
                // The data stays long enough for the smaller size.
                grid.Size.X--;
                break;
            case "bits":
                grid.BitsPerPixel = grid.BitsPerPixel == 1 ? 8 : 1;
                break;
            case "data":
                grid.Data = Google.Protobuf.ByteString.CopyFrom(grid.Data.Span[..^1]);
                break;
            default:
                Assert.Fail(fault);
                break;
        }
    }
}
