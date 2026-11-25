using System.Text;
using System.Xml;
using SC2AICommander.Core;
using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class MapReaderTests
{
    private static readonly int[] ExpectedMinerals = [128, 112, 128, 112, 140];
    private static readonly int[] ExpectedGas = [32, 28, 32, 28, 28];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void SizeAndPlayableAreaMatchAnswer()
    {
        foreach (var name in TestMaps.Names)
        {
            var answer = TestMaps.ReadAnswer(name);

            var byPath = MapReader.Read(TestMaps.MapPath(name));
            using var stream = File.OpenRead(TestMaps.MapPath(name));
            var byStream = MapReader.Read(stream, leaveOpen: true);

            foreach (var map in new[] { byPath, byStream })
            {
                Assert.AreEqual(answer.Width, map.Width, name);
                Assert.AreEqual(answer.Height, map.Height, name);
                Assert.AreEqual(answer.Playable, map.PlayableArea, name);
            }
        }

        var acropolis = TestMaps.Load("AcropolisLE");
        Assert.AreEqual(176, acropolis.Width);
        Assert.AreEqual(184, acropolis.Height);
        Assert.AreEqual(new MapRect(18, 18, 158, 154), acropolis.PlayableArea);
    }

    [TestMethod]
    public void StreamLeaveOpen()
    {
        using var kept = File.OpenRead(TestMaps.MapPath("AcropolisLE"));
        _ = MapReader.Read(kept, leaveOpen: true);
        Assert.IsTrue(kept.CanRead);

        var closed = File.OpenRead(TestMaps.MapPath("AcropolisLE"));
        _ = MapReader.Read(closed);
        Assert.IsFalse(closed.CanRead);

        // A failed read closes the stream unless it is left open.
        var failing = new MemoryStream(Encoding.ASCII.GetBytes("Standard Data: Core.SC2Mod"));
        Assert.Throws<MapLoadException>(() => MapReader.Read(failing));
        Assert.IsFalse(failing.CanRead);
    }

    [TestMethod]
    public void MissingPathIsNotWrapped()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "Maps", "NoSuchMap.SC2Map");

        Assert.ThrowsExactly<FileNotFoundException>(() => MapReader.Read(path));
    }

    [TestMethod]
    public void TextFileIsCorrupted()
    {
        var bytes = Encoding.ASCII.GetBytes("Standard Data: Core.SC2Mod");

        var ex = Assert.ThrowsExactly<MapLoadException>(() => MapReader.Read(new MemoryStream(bytes)));

        Assert.AreEqual(MapLoadFailure.Corrupted, ex.Failure);
        Assert.IsInstanceOfType<InvalidDataException>(ex.InnerException);
    }

    [TestMethod]
    public void MissingMapInfoIsCorrupted()
    {
        var bytes = TestMaps.RebuildMap("AcropolisLE", (name, data) => name == TestMaps.MapInfo ? null : data);

        var ex = Assert.ThrowsExactly<MapLoadException>(() => MapReader.Read(new MemoryStream(bytes)));

        Assert.AreEqual(MapLoadFailure.Corrupted, ex.Failure);
        Assert.IsInstanceOfType<FileNotFoundException>(ex.InnerException);
    }

    [TestMethod]
    public void OldFormatIsUnsupported()
    {
        var bytes = TestMaps.RebuildMap("AcropolisLE", (name, data) =>
        {
            if (name != TestMaps.MapInfo)
            {
                return null;
            }

            var changed = (byte[])data.Clone();
            BitConverter.GetBytes(31).CopyTo(changed, 4);
            return changed;
        });

        var ex = Assert.ThrowsExactly<MapLoadException>(() => MapReader.Read(new MemoryStream(bytes)));

        Assert.AreEqual(MapLoadFailure.UnsupportedFormat, ex.Failure);
        Assert.AreEqual(31, ex.FormatVersion);
        Assert.IsNull(ex.InnerException);
    }

    [TestMethod]
    public void ShortPathingIsCorrupted()
    {
        var bytes = TestMaps.RebuildMap("AcropolisLE", (name, data) => name == TestMaps.Pnp ? data[..100] : data);

        var ex = Assert.ThrowsExactly<MapLoadException>(() => MapReader.Read(new MemoryStream(bytes)));

        Assert.AreEqual(MapLoadFailure.Corrupted, ex.Failure);
    }

    [TestMethod]
    public void BrokenObjectsXmlIsCorrupted()
    {
        var bytes = TestMaps.RebuildMap(
            "AcropolisLE",
            (name, data) => name == TestMaps.Objects ? Encoding.ASCII.GetBytes("<PlacedObjects") : data);

        var ex = Assert.ThrowsExactly<MapLoadException>(() => MapReader.Read(new MemoryStream(bytes)));

        Assert.AreEqual(MapLoadFailure.Corrupted, ex.Failure);
        Assert.IsInstanceOfType<XmlException>(ex.InnerException);
    }

    [TestMethod]
    public void StartLocationsAndResourcesMatchAnswer()
    {
        for (var i = 0; i < TestMaps.Names.Length; i++)
        {
            var name = TestMaps.Names[i];
            var answer = TestMaps.ReadAnswer(name);
            var map = TestMaps.Load(name);

            CollectionAssert.AreEquivalent(TestMaps.AnswerStartLocations(answer), map.StartLocations.ToList(), name);

            var minerals = map.Objects.Count(o => o.Kind == MapObjectKind.Mineral);
            var gas = map.Objects.Count(o => o.Kind == MapObjectKind.Gas);
            Assert.AreEqual(ExpectedMinerals[i], minerals, name);
            Assert.AreEqual(ExpectedGas[i], gas, name);
            Assert.AreEqual(TestMaps.AnswerNeutralMinerals(answer), minerals, name);
            Assert.AreEqual(TestMaps.AnswerNeutralGas(answer), gas, name);
        }

        var acropolis = TestMaps.Load("AcropolisLE");
        CollectionAssert.AreEquivalent(
            new[] { new MapPoint(33.5, 138.5), new MapPoint(142.5, 33.5) },
            acropolis.StartLocations.ToList());
    }

    [TestMethod]
    public void PlayableAreaSkipsLeadingStringsAndRoundsToEven()
    {
        var bytes = TestMaps.RebuildMap("AcropolisLE", (name, data) =>
        {
            if (name != TestMaps.MapInfo)
            {
                return data;
            }

            var original = TestMaps.PlayableAreaOffset(data);
            var changed = new List<byte>(data);
            changed.InsertRange(32, Encoding.ASCII.GetBytes("test.tga\0"));
            var result = changed.ToArray();
            BitConverter.GetBytes(2).CopyTo(result, 28);
            int[] area = [17, 17, 159, 155];
            for (var i = 0; i < 4; i++)
            {
                BitConverter.GetBytes(area[i]).CopyTo(result, original + 9 + i * 4);
            }

            return result;
        });

        var map = MapReader.Read(new MemoryStream(bytes));

        Assert.AreEqual(176, map.Width);
        Assert.AreEqual(184, map.Height);
        Assert.AreEqual(new MapRect(18, 18, 158, 154), map.PlayableArea);

        var checkedCells = 0;
        for (var y = 17; y < 155; y++)
        {
            for (var x = 17; x < 159; x++)
            {
                if (x is 17 or 158 || y is 17 or 154)
                {
                    checkedCells++;
                    Assert.IsFalse(map.Pathing[x, y], $"Pathing ({x},{y})");
                    Assert.IsFalse(map.Placement[x, y], $"Placement ({x},{y})");
                }
            }
        }

        TestContext.WriteLine($"checked cells: {checkedCells}");
        Assert.AreEqual(556, checkedCells);
    }

    /// <summary>
    /// Development test (not an acceptance criterion): damaged inner file data must surface as
    /// <see cref="MapLoadException"/>, never as a raw package exception.
    /// </summary>
    [TestMethod]
    public void DamagedInnerDataIsWrappedAsCorrupted()
    {
        var original = File.ReadAllBytes(TestMaps.MapPath("AcropolisLE"));
        var random = new Random(20261125);
        var wrappedDecompression = 0;
        var corrupted = 0;

        for (var i = 0; i < 300; i++)
        {
            var bytes = (byte[])original.Clone();
            var offset = random.Next(1024, bytes.Length - 64);
            for (var k = 0; k < 64; k++)
            {
                bytes[offset + k] ^= (byte)random.Next(1, 256);
            }

            try
            {
                MapReader.Read(new MemoryStream(bytes));
            }
            catch (MapLoadException ex)
            {
                Assert.AreEqual(MapLoadFailure.Corrupted, ex.Failure, $"case {i}, offset {offset}");
                corrupted++;
                if (ex.InnerException is InvalidDataException)
                {
                    wrappedDecompression++;
                }
            }
            catch (Exception ex)
            {
                Assert.Fail($"case {i}, offset {offset}: unwrapped {ex.GetType().FullName}: {ex.Message}");
            }
        }

        TestContext.WriteLine($"corrupted: {corrupted}, wrapped decompression errors: {wrappedDecompression}");
        Assert.IsTrue(wrappedDecompression > 0, "No case reached a decompression error; the test no longer exercises it.");
    }
}
