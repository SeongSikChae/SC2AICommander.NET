using SC2AICommander.Core;

namespace SC2AICommander.Replay;

/// <summary>A unit placed in the map file.</summary>
public sealed class MapObject
{
    internal MapObject(MapObjectKind kind, string unitType, MapPoint position)
    {
        Kind = kind;
        UnitType = unitType;
        Position = position;
    }

    public MapObjectKind Kind { get; }

    public string UnitType { get; }

    public MapPoint Position { get; }
}
