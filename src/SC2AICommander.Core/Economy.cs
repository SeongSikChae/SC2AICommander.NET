namespace SC2AICommander.Core;

/// <summary>The resources and supply of the observing player, as the game reports them.</summary>
public sealed record Economy
{
    public required int Minerals { get; init; }

    public required int Vespene { get; init; }

    /// <summary>The game drops a half from it.</summary>
    public required int SupplyUsed { get; init; }

    /// <summary>The game cuts it at 200.</summary>
    public required int SupplyCap { get; init; }

    public required int WorkerCount { get; init; }

    public required float MineralRate { get; init; }

    public required float VespeneRate { get; init; }
}
