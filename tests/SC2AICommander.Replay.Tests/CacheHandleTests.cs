using System.Text;
using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class CacheHandleTests
{
    private static readonly byte[] HashA = Enumerable.Range(0, 32).Select(i => (byte)(0xA0 + i)).ToArray();
    private static readonly byte[] HashB = Enumerable.Range(0, 32).Select(i => (byte)(i * 7 + 3)).ToArray();
    private static readonly byte[] HashC = Enumerable.Range(0, 32).Select(i => (byte)(255 - i * 5)).ToArray();

    /// <summary>A 40 byte handle: <c>s2ma</c>, two zero bytes, the two letter region and the 32 byte hash.</summary>
    internal static byte[] Handle(string region, byte[] hash)
        => [.. Encoding.ASCII.GetBytes("s2ma"), 0, 0, .. Encoding.ASCII.GetBytes(region), .. hash];

    /// <summary>The metadata of a synthetic build 97563 replay with the given cache handles.</summary>
    internal static ReplayInfo InfoWith(params byte[][] handles)
    {
        var bytes = SyntheticReplay.Build(97563, 97563, details => SyntheticReplay.SetCacheHandles(details, handles), _ => { });
        using var reader = ReplayReader.Open(new MemoryStream(bytes));
        return reader.Info;
    }

    [TestMethod]
    public void HandlesSplitInOrder()
    {
        var info = InfoWith(Handle("US", HashA), Handle("US", HashB), Handle("EU", HashC));

        Assert.HasCount(3, info.CacheHandles);
        string[] regions = ["US", "US", "EU"];
        byte[][] hashes = [HashA, HashB, HashC];
        for (var i = 0; i < 3; i++)
        {
            Assert.AreEqual("s2ma", info.CacheHandles[i].Extension);
            Assert.AreEqual(regions[i], info.CacheHandles[i].Region);
            Assert.AreEqual(Convert.ToHexStringLower(hashes[i]), info.CacheHandles[i].Hash);
        }
    }

    [TestMethod]
    public void WrongLengthHandleIsDropped()
    {
        var info = InfoWith(Handle("US", HashA), Handle("US", HashB)[..39], Handle("US", HashB), Handle("EU", HashC));

        Assert.HasCount(3, info.CacheHandles);
        Assert.AreEqual(Convert.ToHexStringLower(HashA), info.CacheHandles[0].Hash);
        Assert.AreEqual(Convert.ToHexStringLower(HashB), info.CacheHandles[1].Hash);
        Assert.AreEqual(Convert.ToHexStringLower(HashC), info.CacheHandles[2].Hash);
    }

    [TestMethod]
    public void RealReplayHasNoHandles()
    {
        using var reader = ReplayReader.Open(RealReplay.Path);

        Assert.IsEmpty(reader.Info.CacheHandles);
    }
}
