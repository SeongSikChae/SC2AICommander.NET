using SC2AICommander.Core;
using SC2AICommander.GameData;
using SC2AICommander.Observations.Tests.TestData;
using SC2APIProtocol;

namespace SC2AICommander.Observations.Tests;

[TestClass]
public sealed class ExpansionTests
{
    private const int CommandCenter = 18;
    private const int Refinery = 20;
    private const int Mineral = 341;
    private const int Geyser = 342;
    private const int Wall = 1996;

    [TestMethod]
    public void MapAnswersGiveOneExpansionPerBase()
    {
        foreach (var name in MapAnswerData.Names)
        {
            var answer = MapAnswerData.Read(name);
            var resources = answer.Units
                .Where(unit => unit.Alliance == Alliance.Neutral
                    && GameDataTable.Default.GetUnit(unit.Type) is { HasMinerals: true } or { HasVespene: true }
                    && unit.Type != Wall)
                .ToList();
            var starts = answer.EnemyStarts.Select(point => new MapPoint(point.X, point.Y))
                .Concat(answer.Units
                    .Where(unit => unit.Alliance == Alliance.Self && unit.Type == CommandCenter)
                    .Select(unit => new MapPoint(unit.X, unit.Y)))
                .ToList();
            Assert.HasCount(2, starts, name);
            if (name == "WorldofSleepersLE")
            {
                Assert.AreEqual(12, answer.Units.Count(unit => unit.Type == Wall), name);
            }

            foreach (var display in new[] { DisplayType.Visible, DisplayType.Snapshot })
            {
                var builder = new GameStateBuilder(answer.GameInfo(), Messages.Me);
                var expansions = builder
                    .Apply(Messages.Observation(0, answer.Width, answer.Height, Lines(answer, display)))
                    .Map.Expansions;

                var at = $"{name} {display}";
                foreach (var start in starts)
                {
                    Assert.Contains(start, expansions, at);
                }

                foreach (var resource in resources)
                {
                    Assert.AreEqual(
                        1, expansions.Count(place => IsNear(place, resource)),
                        $"{at} ({resource.X}, {resource.Y})");
                }

                foreach (var place in expansions)
                {
                    Assert.IsGreaterThanOrEqualTo(
                        9, resources.Count(resource => IsNear(place, resource)), $"{at} {place}");
                }
            }
        }
    }

    [TestMethod]
    public void ResourcesAreGroupedAndWallsOnlyBlock()
    {
        // (1)
        AssertExpansions(Expansions(Geysers((10.5f, 10.5f))), new MapPoint(10.5, 3.5));

        // (2)
        var one = Minerals((20, 10.5f));
        AssertExpansions(Expansions(one), new MapPoint(19.5, 4.5));

        // (3), (4): exactly nine cells apart, and joined through the one between.
        Assert.HasCount(1, Expansions(Minerals((20, 20.5f), (29, 20.5f))));
        Assert.HasCount(1, Expansions(Minerals((20, 20.5f), (29, 20.5f), (38, 20.5f))));

        // (5)
        var apart = Minerals((20, 20.5f), (30, 20.5f));
        Assert.HasCount(2, Expansions(apart));

        // (6)
        var refinery = Messages.Own(900, Refinery, 50, 30.5f);
        AssertExpansions(Expansions([.. Minerals((20, 10.5f)), refinery]), new MapPoint(19.5, 4.5));

        // (7), (8)
        var wall = Messages.Neutral(800, Wall, 20, 4.5f);
        AssertExpansions(Expansions([.. Minerals((20, 10.5f)), wall]), new MapPoint(19.5, 16.5));
        AssertExpansions(Expansions([wall]));

        // (9)
        AssertExpansions(Expansions(apart, (_, _) => false));

        // (10)
        var builder = new GameStateBuilder(Messages.GameInfo(64, 48), Messages.Me);
        var first = builder.Apply(Messages.Observation(0, 64, 48, apart)).Map.Expansions;
        var later = builder.Apply(Messages.Observation(8, 64, 48).Dead([.. apart.Select(unit => unit.Tag)]));
        Assert.IsEmpty(later.NeutralUnits);
        CollectionAssert.AreEqual(first.ToArray(), later.Map.Expansions.ToArray());
    }

    private static Unit[] Minerals(params (float X, float Y)[] centers) =>
        [.. centers.Select((center, i) => Messages.Neutral((ulong)(100 + i), Mineral, center.X, center.Y))];

    private static Unit[] Geysers(params (float X, float Y)[] centers) =>
        [.. centers.Select((center, i) => Messages.Neutral((ulong)(100 + i), Geyser, center.X, center.Y))];

    private static IReadOnlyList<MapPoint> Expansions(Unit[] units, Func<int, int, bool>? placement = null) =>
        new GameStateBuilder(Messages.GameInfo(64, 48, placement), Messages.Me)
            .Apply(Messages.Observation(0, 64, 48, units))
            .Map.Expansions;

    private static void AssertExpansions(IReadOnlyList<MapPoint> actual, params MapPoint[] expected) =>
        CollectionAssert.AreEqual(expected, actual.ToArray(), string.Join(" ", actual));

    // Every unit of the first observation, the resources shown as the display type.
    private static Unit[] Lines(MapAnswerData answer, DisplayType resources) =>
    [
        .. answer.Units.Select((unit, i) =>
        {
            var isResource = unit.Alliance == Alliance.Neutral
                && GameDataTable.Default.GetUnit(unit.Type) is { HasMinerals: true } or { HasVespene: true };
            var owner = unit.Alliance switch
            {
                Alliance.Self => (int)Messages.Me,
                Alliance.Neutral => Messages.NeutralOwner,
                _ => (int)Messages.Opponent,
            };
            return Messages.Line(
                isResource ? resources : DisplayType.Visible, unit.Alliance, owner, (ulong)(i + 1), unit.Type,
                unit.X, unit.Y, 1);
        }),
    ];

    private static bool IsNear(MapPoint place, AnswerUnit resource)
    {
        var dx = place.X - resource.X;
        var dy = place.Y - resource.Y;
        return (dx * dx) + (dy * dy) <= 81;
    }
}
