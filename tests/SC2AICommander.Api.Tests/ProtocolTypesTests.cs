using System.Text.RegularExpressions;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class ProtocolTypesTests
{
    [TestMethod]
    public void AllTopLevelProtoTypesArePublicInNamespace()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "TestData", "s2clientprotocol");
        var files = Directory.GetFiles(dir, "*.proto");
        Assert.AreEqual(10, files.Length);

        var pattern = new Regex(@"^(message|enum)\s+(\w+)");
        var messages = new List<string>();
        var enums = new List<string>();
        foreach (var file in files)
        {
            foreach (var line in File.ReadLines(file))
            {
                var m = pattern.Match(line);
                if (!m.Success) continue;
                (m.Groups[1].Value == "message" ? messages : enums).Add(m.Groups[2].Value);
            }
        }

        Assert.AreEqual(146, messages.Count);
        Assert.AreEqual(13, enums.Count);

        var assembly = typeof(Request).Assembly;
        foreach (var name in messages.Concat(enums))
        {
            var type = assembly.GetType("SC2APIProtocol." + name);
            Assert.IsNotNull(type, name);
            Assert.IsTrue(type.IsPublic, name);
        }
        Assert.IsNotNull(assembly.GetType("SC2APIProtocol.Request"));
        Assert.IsNotNull(assembly.GetType("SC2APIProtocol.Response"));
    }
}
