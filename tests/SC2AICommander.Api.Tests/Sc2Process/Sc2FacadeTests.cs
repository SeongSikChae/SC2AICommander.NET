using System.Reflection;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2FacadeTests
{
    [TestMethod]
    public void ApiAssemblyHasNoProcessOrNativeCalls()
    {
        var assembly = typeof(Sc2Process).Assembly;

        var references = assembly.GetReferencedAssemblies().Select(name => name.Name).ToList();
        var nativeMethods = assembly.GetTypes()
            .SelectMany(type => type.GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
                    | BindingFlags.DeclaredOnly))
            .Where(method => method.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
            .Select(method => $"{method.DeclaringType}.{method.Name}")
            .ToList();

        Assert.DoesNotContain("System.Diagnostics.Process", references);
        Assert.IsEmpty(nativeMethods, string.Join(", ", nativeMethods));
    }
}
