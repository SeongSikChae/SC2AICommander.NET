using Biz.Bizadm.S2Protocol.NET.Decoding;
using Biz.Bizadm.S2Protocol.NET.Protocols;
using SC2AICommander.Replay.Tests.TestData;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class ReplayLoadErrorTests
{
    [TestMethod]
    public void TruncatedDetailsIsCorrupted()
    {
        byte[] bytes = RealReplay.Rebuild((name, data) =>
            name == RealReplay.Details && data is not null ? data[..(data.Length / 2)] : data);

        using var reader = ReplayReader.Open(new MemoryStream(bytes));
        var ex = Assert.Throws<ReplayLoadException>(() => _ = reader.Info);

        Assert.AreEqual(ReplayLoadFailure.Corrupted, ex.Failure);
        Assert.AreEqual(97563, ex.BaseBuild);
        Assert.IsInstanceOfType<CorruptedReplayException>(ex.InnerException);
    }

    [TestMethod]
    public void TruncatedFileIsCorrupted()
    {
        var bytes = File.ReadAllBytes(RealReplay.Path)[..1000];

        var ex = Assert.Throws<ReplayLoadException>(() => ReplayReader.Open(new MemoryStream(bytes)));

        Assert.AreEqual(ReplayLoadFailure.Corrupted, ex.Failure);
        Assert.IsInstanceOfType<InvalidDataException>(ex.InnerException);
    }

    [TestMethod]
    public void MissingDetailsIsCorrupted()
    {
        byte[] bytes = RealReplay.Rebuild((name, data) => name == RealReplay.Details ? null : data);

        using var reader = ReplayReader.Open(new MemoryStream(bytes));
        var ex = Assert.Throws<ReplayLoadException>(() => _ = reader.Info);

        Assert.AreEqual(ReplayLoadFailure.Corrupted, ex.Failure);
        Assert.IsInstanceOfType<FileNotFoundException>(ex.InnerException);
    }

    [TestMethod]
    public void UnsupportedBuildCarriesBuild()
    {
        var bytes = SyntheticReplay.Build(97425, 97500, _ => { }, _ => { });

        var ex = Assert.Throws<ReplayLoadException>(() => ReplayReader.Open(new MemoryStream(bytes)));

        Assert.AreEqual(ReplayLoadFailure.UnsupportedBuild, ex.Failure);
        Assert.IsInstanceOfType<UnsupportedProtocolException>(ex.InnerException);
        Assert.AreEqual(97500, ex.BaseBuild);
    }

    // Development test, not used to judge an acceptance criterion.
    [TestMethod]
    public void CorruptedCompressionWhileEnumerating()
    {
        // Keep only the game event file so the middle of the packed bytes lies inside its compressed data.
        byte[] bytes = RealReplay.Rebuild((name, data) => name == RealReplay.GameEvents ? data : null);
        Array.Fill(bytes, (byte)0xFF, bytes.Length / 2, 64);

        using var reader = ReplayReader.Open(new MemoryStream(bytes));
        var ex = Assert.Throws<ReplayLoadException>(() => reader.ReadGameEvents().Count());

        Assert.AreEqual(ReplayLoadFailure.Corrupted, ex.Failure);
        Assert.IsTrue(ex.InnerException is CorruptedReplayException or InvalidDataException);
    }
}
