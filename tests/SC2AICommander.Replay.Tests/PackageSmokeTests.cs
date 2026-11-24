using Biz.Bizadm.MPQ.NET;
using Biz.Bizadm.S2Protocol.NET.Protocols;

namespace SC2AICommander.Replay.Tests;

[TestClass]
public sealed class PackageSmokeTests
{
    [TestMethod]
    public void MpqRoundTrip()
    {
        var path = Path.Combine(Path.GetTempPath(), $"sc2aicommander-{Guid.NewGuid():N}.mpq");
        byte[] expected = [1, 2, 3, 4, 5, 250, 251, 252];
        const string name = "smoke.bin";

        try
        {
            using (var archive = MpqArchive.Create(path))
            {
                using var input = new MemoryStream(expected);
                archive.AddFile(name, input);
                archive.Flush();
            }

            using (var archive = MpqArchive.Open(path))
            {
                using var stream = archive.OpenFile(name);
                using var output = new MemoryStream();
                stream.CopyTo(output);

                CollectionAssert.AreEqual(expected, output.ToArray());
            }
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [TestMethod]
    public void S2ProtocolLatestBuildResolves()
    {
        var builds = S2ProtocolRegistry.Builds;

        Assert.IsTrue(builds.Count >= 1);

        var protocol = S2ProtocolRegistry.Get(builds[builds.Count - 1]);

        Assert.IsNotNull(protocol);
    }
}
