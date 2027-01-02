using SC2AICommander.Core;
using SC2AICommander.Observations.Tests.TestData;
using SC2APIProtocol;

namespace SC2AICommander.Observations.Tests;

[TestClass]
public sealed class MapTests
{
    private const int CommandCenter = 18;
    private const int FlyingCommandCenter = 36;
    private const int Nexus = 59;
    private const int Hatchery = 86;

    [TestMethod]
    public void GridsMatchTheMapAnswers()
    {
        foreach (var name in MapAnswerData.Names)
        {
            var answer = MapAnswerData.Read(name);
            var builder = new GameStateBuilder(answer.GameInfo(), Messages.Me);

            var states = new[]
            {
                builder.Apply(Messages.Observation(0, answer.Width, answer.Height)),
                builder.Apply(Messages.Observation(8, answer.Width, answer.Height)),
            };

            foreach (var state in states)
            {
                var map = state.Map;
                var playable = answer.Playable;
                Assert.AreEqual(
                    new MapRect(playable[0], playable[1], playable[2], playable[3]), map.PlayableArea, name);
                foreach (var grid in new[] { map.Pathing.Width, map.Placement.Width, map.TerrainHeight.Width })
                {
                    Assert.AreEqual(answer.Width, grid, name);
                }

                for (var y = 0; y < answer.Height; y++)
                {
                    for (var x = 0; x < answer.Width; x++)
                    {
                        var i = (y * answer.Width) + x;
                        var at = $"{name} ({x}, {y})";
                        Assert.AreEqual(Bit(answer.Pathing, i), map.Pathing[x, y], at);
                        Assert.AreEqual(Bit(answer.Placement, i), map.Placement[x, y], at);
                        Assert.AreEqual(
                            (answer.TerrainHeight[i] * 32f / 255f) - 16f, map.TerrainHeight[x, y], 0.001f, at);
                    }
                }
            }
        }
    }

    [TestMethod]
    public void VisibilityAndCreepFollowEachObservation()
    {
        const int Width = 11;
        const int Height = 7;
        var builder = new GameStateBuilder(Messages.GameInfo(Width, Height), Messages.Me);
        var cases = new (Func<int, int, byte> Visibility, Func<int, int, bool> Creep)[]
        {
            ((x, y) => (byte)((x + y) % 4), (x, y) => (x + (2 * y)) % 3 == 0),
            ((x, y) => (byte)(((3 * x) + y + 1) % 4), (x, y) => (x * y) % 2 == 1),
        };

        var loop = 0u;
        foreach (var (visibility, creep) in cases)
        {
            var observation = Messages.Observation(loop += 8, Width, Height);
            observation.Observation.RawData.MapState.Visibility = Messages.Bytes(Width, Height, visibility);
            observation.Observation.RawData.MapState.Creep = Messages.Bits(Width, Height, creep);

            var state = builder.Apply(observation);

            Assert.AreEqual(Width, state.Visibility!.Width);
            Assert.AreEqual(Height, state.Visibility.Height);
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var expected = visibility(x, y) switch
                    {
                        2 => CellVisibility.Visible,
                        1 => CellVisibility.Seen,
                        _ => CellVisibility.Unseen,
                    };
                    Assert.AreEqual(expected, state.Visibility[x, y], $"({x}, {y})");
                    Assert.AreEqual(creep(x, y), state.Creep![x, y], $"({x}, {y})");
                }
            }
        }
    }

    [TestMethod]
    public void StartLocations()
    {
        var info = Messages.GameInfo();
        info.StartRaw.StartLocations.Clear();
        info.StartRaw.StartLocations.Add(
            [new Point2D { X = 28.5f, Y = 28.5f }, new Point2D { X = 28.5f, Y = 3.5f }]);
        var enemyStarts = new[] { new MapPoint(28.5, 28.5), new MapPoint(28.5, 3.5) };

        var builder = new GameStateBuilder(info, Messages.Me);
        var first = builder.Apply(Messages.Observation(0, Messages.Own(1, CommandCenter, 5.5f, 5.5f)));
        var later = builder.Apply(Messages.Observation(
            8,
            Messages.Own(1, FlyingCommandCenter, 12.5f, 12.5f),
            Messages.Own(2, CommandCenter, 20.5f, 5.5f)));

        foreach (var state in new[] { first, later })
        {
            CollectionAssert.AreEqual(enemyStarts, state.Map.EnemyStartLocations.ToArray());
            Assert.AreEqual(new MapPoint(5.5, 5.5), state.Map.OwnStartLocation);
        }

        var none = new GameStateBuilder(info, Messages.Me);
        Assert.IsNull(none.Apply(Messages.Observation(0)).Map.OwnStartLocation);
        Assert.IsNull(
            none.Apply(Messages.Observation(8, Messages.Own(1, CommandCenter, 5.5f, 5.5f))).Map.OwnStartLocation);

        var two = new GameStateBuilder(info, Messages.Me).Apply(Messages.Observation(
            0, Messages.Own(1, CommandCenter, 5.5f, 5.5f), Messages.Own(2, CommandCenter, 20.5f, 5.5f)));
        Assert.IsNull(two.Map.OwnStartLocation);

        foreach (var type in new[] { Nexus, Hatchery })
        {
            var state = new GameStateBuilder(info, Messages.Me).Apply(
                Messages.Observation(0, Messages.Own(1, type, 7.5f, 9.5f)));
            Assert.AreEqual(new MapPoint(7.5, 9.5), state.Map.OwnStartLocation, $"type {type}");
        }
    }

    private static bool Bit(byte[] data, int cell) => (data[cell / 8] & (0x80 >> (cell % 8))) != 0;
}
