namespace SC2AICommander.Core;

/// <summary>The parts of a map that stay the same during a game.</summary>
public sealed record GameMap
{
    private readonly IReadOnlyList<MapPoint> _enemyStartLocations = [];
    private readonly IReadOnlyList<MapPoint> _expansions = [];

    public required MapRect PlayableArea { get; init; }

    /// <summary>The pathable cells at the start of the game.</summary>
    public required Grid<bool> Pathing { get; init; }

    /// <summary>The ground that can be built on, including cells a building or a resource takes up.</summary>
    public required Grid<bool> Placement { get; init; }

    public required Grid<float> TerrainHeight { get; init; }

    public MapPoint? OwnStartLocation { get; init; }

    public required IReadOnlyList<MapPoint> EnemyStartLocations
    {
        get => _enemyStartLocations;
        init => _enemyStartLocations = Array.AsReadOnly(value.ToArray());
    }

    /// <summary>
    /// The town hall centers of the expansions, the start locations among them, in no particular order.
    /// </summary>
    public required IReadOnlyList<MapPoint> Expansions
    {
        get => _expansions;
        init => _expansions = Array.AsReadOnly(value.ToArray());
    }
}
