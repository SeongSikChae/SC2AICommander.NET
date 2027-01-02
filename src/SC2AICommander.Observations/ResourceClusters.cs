namespace SC2AICommander.Observations;

/// <summary>Resources sorted into the groups town halls are placed for.</summary>
/// <param name="Clusters">The groups that are each given an expansion.</param>
/// <param name="Walls">The mineral walls, which are only kept away from.</param>
internal sealed record ResourceGroups(
    IReadOnlyList<IReadOnlyList<Resource>> Clusters, IReadOnlyList<Resource> Walls);

internal static class ResourceClusters
{
    private const int MineralWallType = 1996;

    private const double LinkDistance = 9;

    /// <summary>
    /// Puts resources that are at most nine cells apart, directly or through others, into one cluster.
    /// </summary>
    public static ResourceGroups Group(IEnumerable<(int Type, Resource Resource)> resources)
    {
        var byWall = resources.ToLookup(entry => entry.Type == MineralWallType, entry => entry.Resource);
        var remaining = byWall[false].ToList();
        var clusters = new List<IReadOnlyList<Resource>>();
        while (remaining.Count > 0)
        {
            var cluster = new List<Resource> { remaining[^1] };
            remaining.RemoveAt(remaining.Count - 1);
            for (var i = 0; i < cluster.Count; i++)
            {
                var member = cluster[i];
                cluster.AddRange(remaining.Where(other => IsLinked(member, other)));
                remaining.RemoveAll(other => IsLinked(member, other));
            }

            clusters.Add(cluster);
        }

        return new ResourceGroups(clusters, [.. byWall[true]]);
    }

    private static bool IsLinked(Resource first, Resource second)
    {
        var dx = first.Center.X - second.Center.X;
        var dy = first.Center.Y - second.Center.Y;
        return (dx * dx) + (dy * dy) <= LinkDistance * LinkDistance;
    }
}
