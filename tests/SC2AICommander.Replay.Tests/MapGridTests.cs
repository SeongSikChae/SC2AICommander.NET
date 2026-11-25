using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class MapGridTests
{
    private static readonly double[] PathingMinimum = [92, 79, 80, 88, 79];
    private static readonly double[] PlacementMinimum = [93, 87, 92, 93, 83];
    private static readonly double[] HeightMinimum = [91, 95, 92, 92, 91];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void PathingMatchesAnswer()
    {
        for (var i = 0; i < TestMaps.Names.Length; i++)
        {
            var name = TestMaps.Names[i];
            var answer = TestMaps.ReadAnswer(name);
            var map = TestMaps.Load(name);
            var compare = TestMaps.ComparisonCells(answer);

            var outsideWalkable = 0;
            var falseUnwalkable = 0;
            var cells = 0;
            var same = 0;
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width; x++)
                {
                    var index = y * map.Width + x;
                    if (!map.PlayableArea.Contains(x, y) && map.Pathing[x, y])
                    {
                        outsideWalkable++;
                    }

                    if (!compare[index])
                    {
                        continue;
                    }

                    cells++;
                    if (map.Pathing[x, y] == answer.Pathing[index])
                    {
                        same++;
                    }

                    if (!map.Pathing[x, y] && answer.Pathing[index])
                    {
                        falseUnwalkable++;
                    }
                }
            }

            var rate = 100.0 * same / cells;
            TestContext.WriteLine($"{name}: pathing match {rate:F2}% of {cells} cells, unwalkable but answer walkable {falseUnwalkable}, walkable outside playable {outsideWalkable}");
            Assert.AreEqual(0, outsideWalkable, name);
            Assert.AreEqual(0, falseUnwalkable, name);
            Assert.IsGreaterThanOrEqualTo(PathingMinimum[i], rate, $"{name} {rate:F2}%");
        }
    }

    [TestMethod]
    public void PlacementMatchesAnswer()
    {
        for (var i = 0; i < TestMaps.Names.Length; i++)
        {
            var name = TestMaps.Names[i];
            var answer = TestMaps.ReadAnswer(name);
            var map = TestMaps.Load(name);
            var compare = TestMaps.ComparisonCells(answer);

            var cells = 0;
            var same = 0;
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width; x++)
                {
                    var index = y * map.Width + x;
                    if (!compare[index])
                    {
                        continue;
                    }

                    cells++;
                    if (map.Placement[x, y] == answer.Placement[index])
                    {
                        same++;
                    }
                }
            }

            var rate = 100.0 * same / cells;
            TestContext.WriteLine($"{name}: placement match {rate:F2}% of {cells} cells");
            Assert.IsGreaterThanOrEqualTo(PlacementMinimum[i], rate, $"{name} {rate:F2}%");
        }
    }

    [TestMethod]
    public void HeightMatchesAnswer()
    {
        for (var i = 0; i < TestMaps.Names.Length; i++)
        {
            var name = TestMaps.Names[i];
            var answer = TestMaps.ReadAnswer(name);
            var map = TestMaps.Load(name);
            var compare = TestMaps.ComparisonCells(answer);

            var cells = 0;
            var near = 0;
            for (var y = 0; y < map.Height; y++)
            {
                for (var x = 0; x < map.Width; x++)
                {
                    var index = y * map.Width + x;
                    if (!compare[index] || !answer.Pathing[index])
                    {
                        continue;
                    }

                    cells++;
                    var value = (int)Math.Round((map.TerrainHeight[x, y] + 16) * 255 / 32);
                    if (Math.Abs(value - answer.Height8[index]) <= 1)
                    {
                        near++;
                    }
                }
            }

            var rate = 100.0 * near / cells;
            TestContext.WriteLine($"{name}: height within one step {rate:F2}% of {cells} cells");
            Assert.IsGreaterThanOrEqualTo(HeightMinimum[i], rate, $"{name} {rate:F2}%");
        }
    }
}
