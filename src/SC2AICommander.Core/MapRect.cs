namespace SC2AICommander.Core;

/// <summary>A cell rectangle: <c>MinX</c>/<c>MinY</c> are inside, <c>MaxX</c>/<c>MaxY</c> are outside.</summary>
public readonly record struct MapRect
{
    public MapRect(int minX, int minY, int maxX, int maxY)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minX);
        ArgumentOutOfRangeException.ThrowIfNegative(minY);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(minX, maxX);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(minY, maxY);
        MinX = minX;
        MinY = minY;
        MaxX = maxX;
        MaxY = maxY;
    }

    public int MinX { get; }

    public int MinY { get; }

    public int MaxX { get; }

    public int MaxY { get; }

    /// <summary>True when cell (<paramref name="x"/>, <paramref name="y"/>) is inside the rectangle.</summary>
    public bool Contains(int x, int y) => x >= MinX && x < MaxX && y >= MinY && y < MaxY;
}
