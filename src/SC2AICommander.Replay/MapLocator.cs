using Biz.Bizadm.MPQ.NET;

namespace SC2AICommander.Replay;

/// <summary>Finds the map file of a replay in map folders or the Battle.net cache.</summary>
public static class MapLocator
{
    /// <summary>
    /// Returns the full path of the map file, or null when none is found. Locked or unreadable cache files
    /// throw their I/O exception.
    /// </summary>
    public static string? Find(ReplayInfo replay, IEnumerable<string> mapFolders, IEnumerable<string> cacheFolders)
    {
        ArgumentNullException.ThrowIfNull(replay);
        ArgumentNullException.ThrowIfNull(mapFolders);
        ArgumentNullException.ThrowIfNull(cacheFolders);

        if (!string.IsNullOrEmpty(replay.MapFileName))
        {
            return FindByFileName(replay.MapFileName, mapFolders);
        }

        return FindInCache(replay.CacheHandles, cacheFolders.ToList());
    }

    private static string? FindByFileName(string fileName, IEnumerable<string> mapFolders)
    {
        foreach (var folder in mapFolders)
        {
            if (!Directory.Exists(folder))
            {
                continue;
            }

            var first = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(file => string.Equals(Path.GetFileName(file), fileName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(file => Path.GetRelativePath(folder, file), StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (first is not null)
            {
                return first;
            }
        }

        return null;
    }

    private static string? FindInCache(IReadOnlyList<CacheHandle> handles, List<string> cacheFolders)
    {
        for (var i = handles.Count - 1; i >= 0; i--)
        {
            var handle = handles[i];
            if (!string.Equals(handle.Extension, "s2ma", StringComparison.Ordinal))
            {
                continue;
            }

            var hash = handle.Hash;
            foreach (var folder in cacheFolders)
            {
                if (!Directory.Exists(folder))
                {
                    continue;
                }

                var path = Path.Combine(folder, hash[0..2], hash[2..4], hash + ".s2ma");
                if (File.Exists(path) && IsMap(path))
                {
                    return path;
                }
            }
        }

        return null;
    }

    private static bool IsMap(string path)
    {
        try
        {
            using var archive = MpqArchive.Open(path, MpqOpenMode.Read, new MpqOpenOptions());
            return archive.Contains("MapInfo");
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
