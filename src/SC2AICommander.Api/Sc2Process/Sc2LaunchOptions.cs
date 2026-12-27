namespace SC2AICommander.Api;

/// <summary>What to launch with <see cref="Sc2Process.StartAsync"/>.</summary>
public sealed record Sc2LaunchOptions
{
    /// <summary>
    /// The SC2 install folder (the one that holds <c>Versions</c>). Null to take it from
    /// <c>StarCraft II/ExecuteInfo.txt</c> in the user's documents folder.
    /// </summary>
    public string? InstallFolder { get; init; }

    /// <summary>The build number to launch. Null for the highest installed build.</summary>
    public int? BaseBuild { get; init; }

    /// <summary>How long to wait, from the call, for SC2 to answer the API. Must be greater than zero.</summary>
    public TimeSpan ReadyTimeout { get; init; } = TimeSpan.FromSeconds(120);
}
