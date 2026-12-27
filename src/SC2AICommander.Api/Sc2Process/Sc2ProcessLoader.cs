using System.Reflection;

namespace SC2AICommander.Api;

/// <summary>Finds the OS specific runtime implementation by name and calls its factory.</summary>
internal static class Sc2ProcessLoader
{
    private const string RuntimeAssemblyName = "SC2AICommander.Api.Sc2Process.Runtime";

    private const string FactoryTypeName = "SC2AICommander.Api.RuntimeSc2ProcessFactory";

    public static Task<ISc2Process> StartAsync(Sc2LaunchOptions options, CancellationToken cancellationToken)
    {
        var factory = Type.GetType($"{FactoryTypeName}, {RuntimeAssemblyName}", throwOnError: false)
            ?? throw new InvalidOperationException(
                $"Runtime implementation '{RuntimeAssemblyName}' is not available. Reference it from the program.");
        var create = factory.GetMethod(
                "Create", BindingFlags.Public | BindingFlags.Static, [typeof(Sc2LaunchOptions), typeof(CancellationToken)])
            ?? throw new InvalidOperationException($"Create method not found on '{FactoryTypeName}'.");
        return (Task<ISc2Process>)create.Invoke(
            null, BindingFlags.DoNotWrapExceptions, binder: null, [options, cancellationToken], culture: null)!;
    }
}
