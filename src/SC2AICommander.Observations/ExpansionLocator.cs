using SC2AICommander.Core;

namespace SC2AICommander.Observations;

internal enum ResourceKind
{
    Mineral,
    Geyser,
}

/// <summary>A resource and its center in world coordinates, which lies on a half cell.</summary>
internal readonly record struct Resource(ResourceKind Kind, MapPoint Center);

/// <summary>Where town halls go: <c>R04-R6</c> of the math model.</summary>
internal static class ExpansionLocator
{
    // A town hall takes up 5 by 5 cells: this many on each side of the cell its center is in.
    private const int TownHallReach = 2;

    /// <summary>
    /// For each group, in order, the center of the town hall that fits in the buildable cells, is not too close to a
    /// resource of any group and has the smallest sum of squared distances to the group. Of equal ones, the smallest
    /// y and then the smallest x is chosen. Null when no town hall fits anywhere.
    /// </summary>
    public static IReadOnlyList<MapPoint?> Locate(
        Grid<bool> placement, IReadOnlyList<IReadOnlyList<Resource>> groups)
    {
        // Distances are whole numbers in half cells.
        var halves = groups.Select(group => group.Select(HalfCells).ToArray()).ToArray();
        var all = halves.SelectMany(group => group).ToArray();
        var places = new List<(int X, int Y)>();
        for (var y = 0; y < placement.Height; y++)
        {
            for (var x = 0; x < placement.Width; x++)
            {
                var place = (X: (2 * x) + 1, Y: (2 * y) + 1);
                if (IsBuildable(placement, x, y) && !all.Any(resource => IsTooClose(place, resource)))
                {
                    places.Add(place);
                }
            }
        }

        return [.. halves.Select(group => Choose(places, group))];
    }

    private static (ResourceKind Kind, int X, int Y) HalfCells(Resource resource) => (
        resource.Kind,
        (int)Math.Round(resource.Center.X * 2),
        (int)Math.Round(resource.Center.Y * 2));

    private static bool IsBuildable(Grid<bool> placement, int centerX, int centerY)
    {
        if (centerX < TownHallReach || centerY < TownHallReach
            || centerX + TownHallReach >= placement.Width || centerY + TownHallReach >= placement.Height)
        {
            return false;
        }

        for (var y = centerY - TownHallReach; y <= centerY + TownHallReach; y++)
        {
            for (var x = centerX - TownHallReach; x <= centerX + TownHallReach; x++)
            {
                if (!placement[x, y])
                {
                    return false;
                }
            }
        }

        return true;
    }

    // Fewer than three free columns and fewer than three free rows, except at some diagonals (R04-R5), written as
    // distances between the centers in half cells.
    private static bool IsTooClose((int X, int Y) townHall, (ResourceKind Kind, int X, int Y) resource)
    {
        var dx = Math.Abs(townHall.X - resource.X);
        var dy = Math.Abs(townHall.Y - resource.Y);
        return resource.Kind == ResourceKind.Mineral
            ? dx <= 11 && dy <= 10 && dx + dy < 21
            : dx <= 12 && dy <= 12 && dx + dy < 22;
    }

    // The places come in ascending y and then x, so the first of equal ones is kept.
    private static MapPoint? Choose(
        List<(int X, int Y)> places, IReadOnlyList<(ResourceKind Kind, int X, int Y)> group)
    {
        MapPoint? chosen = null;
        var best = long.MaxValue;
        foreach (var (x, y) in places)
        {
            var spread = 0L;
            foreach (var resource in group)
            {
                long dx = x - resource.X;
                long dy = y - resource.Y;
                spread += (dx * dx) + (dy * dy);
            }

            if (spread < best)
            {
                best = spread;
                chosen = new MapPoint(x / 2.0, y / 2.0);
            }
        }

        return chosen;
    }
}
