using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class MapLocatorTests
{
    private static readonly byte[] HashH = Enumerable.Range(0, 32).Select(i => (byte)(0x10 + i * 3)).ToArray();
    private static readonly byte[] HashD = Enumerable.Range(0, 32).Select(i => (byte)(0xC0 - i)).ToArray();

    private string _root = null!;

    [TestInitialize]
    public void CreateRoot() => _root = Directory.CreateTempSubdirectory("sc2aicommander-locator-").FullName;

    [TestCleanup]
    public void DeleteRoot() => Directory.Delete(_root, recursive: true);

    private static ReplayInfo RealInfo()
    {
        using var reader = ReplayReader.Open(RealReplay.Path);
        return reader.Info;
    }

    private static string CachePath(string folder, byte[] hash)
    {
        var hex = Convert.ToHexStringLower(hash);
        return Path.Combine(folder, hex[0..2], hex[2..4], hex + ".s2ma");
    }

    private static void Put(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    [TestMethod]
    public void FindsByMapFileName()
    {
        var mapFolder = Path.Combine(_root, "maps");
        var file = Path.Combine(mapFolder, "sub", "deeper", "acropolisle.sc2map");
        Put(file, [1]);

        var found = MapLocator.Find(RealInfo(), [mapFolder], []);

        Assert.AreEqual(file, found);
    }

    [TestMethod]
    public void SameNameUsesFirstRelativePath()
    {
        var mapFolder = Path.Combine(_root, "maps");
        Put(Path.Combine(mapFolder, "b", "AcropolisLE.SC2Map"), [2]);
        Put(Path.Combine(mapFolder, "a", "AcropolisLE.SC2Map"), [1]);

        var found = MapLocator.Find(RealInfo(), [mapFolder], []);

        Assert.AreEqual(Path.Combine(mapFolder, "a", "AcropolisLE.SC2Map"), found);
    }

    [TestMethod]
    public void FindsMapInCacheSkippingDependency()
    {
        var cache = Path.Combine(_root, "cache");
        var mapPath = CachePath(cache, HashH);
        Put(mapPath, File.ReadAllBytes(TestMaps.MapPath("AcropolisLE")));
        Put(CachePath(cache, HashD), "Standard Data: Core.SC2Mod"u8.ToArray());
        var info = CacheHandleTests.InfoWith(CacheHandleTests.Handle("US", HashH), CacheHandleTests.Handle("US", HashD));

        var found = MapLocator.Find(info, [], [cache]);

        Assert.AreEqual(mapPath, found);
    }

    [TestMethod]
    public void NotFoundReturnsNull()
    {
        var cache = Path.Combine(_root, "cache");
        Directory.CreateDirectory(cache);
        var mapFolder = Path.Combine(_root, "maps");
        Directory.CreateDirectory(mapFolder);
        var info = CacheHandleTests.InfoWith(CacheHandleTests.Handle("US", HashH));

        Assert.IsNull(MapLocator.Find(info, [mapFolder], [cache]));
        Assert.IsNull(MapLocator.Find(RealInfo(), [mapFolder], [cache]));
    }

    [TestMethod]
    public void LockedCacheFileThrows()
    {
        var cache = Path.Combine(_root, "cache");
        var mapPath = CachePath(cache, HashH);
        Put(mapPath, File.ReadAllBytes(TestMaps.MapPath("AcropolisLE")));
        var info = CacheHandleTests.InfoWith(CacheHandleTests.Handle("US", HashH));

        using var locked = new FileStream(mapPath, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.ThrowsExactly<IOException>(() => MapLocator.Find(info, [], [cache]));
    }

    [TestMethod]
    public void MissingFoldersAreSkipped()
    {
        var missing = Path.Combine(_root, "missing");
        var mapFolder = Path.Combine(_root, "maps");
        var file = Path.Combine(mapFolder, "AcropolisLE.SC2Map");
        Put(file, [1]);
        var cache = Path.Combine(_root, "cache");
        var mapPath = CachePath(cache, HashH);
        Put(mapPath, File.ReadAllBytes(TestMaps.MapPath("AcropolisLE")));
        var info = CacheHandleTests.InfoWith(CacheHandleTests.Handle("US", HashH));

        Assert.AreEqual(file, MapLocator.Find(RealInfo(), [missing, mapFolder], [missing]));
        Assert.AreEqual(mapPath, MapLocator.Find(info, [missing], [missing, cache]));
    }

    [TestMethod]
    public void NullArgumentsThrow()
    {
        var info = RealInfo();

        Assert.Throws<ArgumentNullException>(() => MapLocator.Find(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => MapLocator.Find(info, null!, []));
        Assert.Throws<ArgumentNullException>(() => MapLocator.Find(info, [], null!));
    }
}
