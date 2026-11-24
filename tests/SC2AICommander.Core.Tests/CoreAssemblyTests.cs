using System.Reflection;

namespace SC2AICommander.Core.Tests;

[TestClass]
public sealed class CoreAssemblyTests
{
    [TestMethod]
    public void CoreAssemblyLoads()
    {
        var assembly = Assembly.Load("SC2AICommander.Core");

        Assert.AreEqual("SC2AICommander.Core", assembly.GetName().Name);
    }
}
