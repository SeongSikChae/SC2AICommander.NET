using SC2AICommander.Core;
using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class MapImageTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void WritesOverlayPng()
    {
        var folder = Path.Combine(TestContext.TestRunResultsDirectory ?? AppContext.BaseDirectory, "maps");
        foreach (var name in TestMaps.Names)
        {
            var map = TestMaps.Load(name);
            var path = Path.Combine(folder, name + ".png");

            MapImage.Write(path, map);

            var bytes = File.ReadAllBytes(path);
            byte[] signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            CollectionAssert.AreEqual(signature, bytes[..8], name);
            Assert.AreEqual(map.Width * MapImage.CellPixels, ReadBigEndian(bytes, 16), name);
            Assert.AreEqual(map.Height * MapImage.CellPixels, ReadBigEndian(bytes, 20), name);
            TestContext.WriteLine($"{name}: {path}");
        }
    }

    [TestMethod]
    public void StartLocationsOnPathableWithResources()
    {
        foreach (var name in TestMaps.Names)
        {
            var map = TestMaps.Load(name);

            Assert.HasCount(2, map.StartLocations, name);
            foreach (var start in map.StartLocations)
            {
                Assert.IsTrue(map.Pathing[(int)Math.Floor(start.X), (int)Math.Floor(start.Y)], $"{name} {start}");
                Assert.AreEqual(8, Near(map, start, MapObjectKind.Mineral), $"{name} {start} minerals");
                Assert.AreEqual(2, Near(map, start, MapObjectKind.Gas), $"{name} {start} gas");
            }
        }
    }

    private static int Near(MapData map, MapPoint start, MapObjectKind kind)
        => map.Objects.Count(o => o.Kind == kind
            && Math.Abs(o.Position.X - start.X) <= 12
            && Math.Abs(o.Position.Y - start.Y) <= 12);

    private static int ReadBigEndian(byte[] bytes, int offset)
        => (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
}
