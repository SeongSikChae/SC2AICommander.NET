using SC2AICommander.Core;

namespace SC2AICommander.Replay;

/// <summary>Build independent map data read from a map file.</summary>
public sealed class MapData
{
    internal MapData(
        int width,
        int height,
        MapRect playableArea,
        IReadOnlyList<MapPoint> startLocations,
        IReadOnlyList<MapObject> objects,
        Grid<bool> pathing,
        Grid<bool> placement,
        Grid<float> terrainHeight)
    {
        Width = width;
        Height = height;
        PlayableArea = playableArea;
        StartLocations = startLocations;
        Objects = objects;
        Pathing = pathing;
        Placement = placement;
        TerrainHeight = terrainHeight;
    }

    public int Width { get; }

    public int Height { get; }

    public MapRect PlayableArea { get; }

    public IReadOnlyList<MapPoint> StartLocations { get; }

    public IReadOnlyList<MapObject> Objects { get; }

    /// <summary>True where units can walk. An approximation without cells covered by doodads.</summary>
    public Grid<bool> Pathing { get; }

    /// <summary>True where buildings can be placed. An approximation without cells covered by doodads.</summary>
    public Grid<bool> Placement { get; }

    /// <summary>Cell height in world units, an approximation from the map file.</summary>
    public Grid<float> TerrainHeight { get; }
}
