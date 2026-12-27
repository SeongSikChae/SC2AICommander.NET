namespace SC2AICommander.Api;

/// <summary>The entry point <c>SC2AICommander.Api</c> finds by name.</summary>
internal static class RuntimeSc2ProcessFactory
{
    public static Task<ISc2Process> Create(Sc2LaunchOptions options, CancellationToken cancellationToken) =>
        Sc2Launcher.LaunchAsync(options, new Sc2LaunchEnvironment(), cancellationToken);
}
