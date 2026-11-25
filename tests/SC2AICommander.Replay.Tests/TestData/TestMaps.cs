using System.Text.Json;
using Biz.Bizadm.MPQ.NET;
using SC2AICommander.Core;

namespace SC2AICommander.Replay.Tests.TestData;

/// <summary>A unit of the first observation in a SC2 API answer.</summary>
internal sealed record AnswerUnit(int Type, int Alliance, double X, double Y, double Z, double Radius);

/// <summary>The SC2 API answer saved for a ladder map (D01_02, D01_04).</summary>
internal sealed class MapAnswer
{
    public required int Width { get; init; }

    public required int Height { get; init; }

    public required MapRect Playable { get; init; }

    public required IReadOnlyList<MapPoint> EnemyStarts { get; init; }

    /// <summary>Row major, row 0 is y = 0.</summary>
    public required bool[] Pathing { get; init; }

    public required bool[] Placement { get; init; }

    /// <summary>One byte per cell.</summary>
    public required byte[] Height8 { get; init; }

    public required IReadOnlyList<AnswerUnit> Units { get; init; }
}

/// <summary>Test map files, answers, comparison cells and map archives with changed parts.</summary>
internal static class TestMaps
{
    public const string MapInfo = "MapInfo";
    public const string Objects = "Objects";
    public const string Pnp = "CellAttribute_Pnp";
    public const string SyncHeight = "t3SyncHeightMap";

    public static readonly string[] Names =
        ["AcropolisLE", "EphemeronLE", "TritonLE", "WintersGateLE", "WorldofSleepersLE"];

    private static readonly int[] MineralTypes = [341, 483, 146, 147, 1996, 1997, 1998, 1999, 884, 885, 665, 666, 796, 797];
    private static readonly int[] GasTypes = [342, 343, 344, 880, 881];

    private static readonly Dictionary<string, MapData> Loaded = [];

    public static string MapPath(string name)
        => Path.Combine(AppContext.BaseDirectory, "TestData", "Maps", name + ".SC2Map");

    public static string AnswerPath(string name)
        => Path.Combine(AppContext.BaseDirectory, "TestData", "MapAnswers", name + ".json");

    /// <summary>Reads the map once per test run.</summary>
    public static MapData Load(string name)
    {
        lock (Loaded)
        {
            if (!Loaded.TryGetValue(name, out var map))
            {
                map = MapReader.Read(MapPath(name));
                Loaded[name] = map;
            }

            return map;
        }
    }

    public static MapAnswer ReadAnswer(string name)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(AnswerPath(name)));
        var root = document.RootElement;
        var width = root.GetProperty("size")[0].GetInt32();
        var height = root.GetProperty("size")[1].GetInt32();
        var p = root.GetProperty("playable");

        return new MapAnswer
        {
            Width = width,
            Height = height,
            Playable = new MapRect(p[0].GetInt32(), p[1].GetInt32(), p[2].GetInt32(), p[3].GetInt32()),
            EnemyStarts = root.GetProperty("enemy_starts").EnumerateArray()
                .Select(e => new MapPoint(e[0].GetDouble(), e[1].GetDouble())).ToList(),
            Pathing = Unpack1Bit(root.GetProperty("pathing"), width * height),
            Placement = Unpack1Bit(root.GetProperty("placement"), width * height),
            Height8 = Convert.FromBase64String(root.GetProperty("height").GetProperty("data").GetString()!),
            Units = root.GetProperty("units").EnumerateArray()
                .Select(u => new AnswerUnit(
                    u.GetProperty("type").GetInt32(),
                    u.GetProperty("alliance").GetInt32(),
                    u.GetProperty("x").GetDouble(),
                    u.GetProperty("y").GetDouble(),
                    u.GetProperty("z").GetDouble(),
                    u.GetProperty("r").GetDouble()))
                .ToList(),
        };
    }

    // Bits run in cell order (row 0 = y 0), the highest bit of each byte first.
    private static bool[] Unpack1Bit(JsonElement image, int count)
    {
        var data = Convert.FromBase64String(image.GetProperty("data").GetString()!);
        var cells = new bool[count];
        for (var i = 0; i < count; i++)
        {
            cells[i] = ((data[i >> 3] >> (7 - (i & 7))) & 1) == 1;
        }

        return cells;
    }

    /// <summary>
    /// The comparison cells: inside the playable area and outside the squares of every answer unit
    /// (radius + 1.5 around the unit).
    /// </summary>
    public static bool[] ComparisonCells(MapAnswer answer)
    {
        var occupied = new bool[answer.Width * answer.Height];
        foreach (var unit in answer.Units)
        {
            var r = unit.Radius + 1.5;
            var x0 = (int)Math.Floor(unit.X - r);
            var y0 = (int)Math.Floor(unit.Y - r);
            for (var y = y0; y <= unit.Y + r; y++)
            {
                for (var x = x0; x <= unit.X + r; x++)
                {
                    if (x >= 0 && y >= 0 && x < answer.Width && y < answer.Height)
                    {
                        occupied[y * answer.Width + x] = true;
                    }
                }
            }
        }

        var cells = new bool[answer.Width * answer.Height];
        for (var y = 0; y < answer.Height; y++)
        {
            for (var x = 0; x < answer.Width; x++)
            {
                var i = y * answer.Width + x;
                cells[i] = answer.Playable.Contains(x, y) && !occupied[i];
            }
        }

        return cells;
    }

    /// <summary>The answer's start locations: enemy starts plus our own town hall (type 18).</summary>
    public static List<MapPoint> AnswerStartLocations(MapAnswer answer)
    {
        var starts = answer.EnemyStarts.ToList();
        starts.AddRange(answer.Units
            .Where(u => u.Alliance == 1 && u.Type == 18)
            .Select(u => new MapPoint(u.X, u.Y)));
        return starts;
    }

    public static int AnswerNeutralMinerals(MapAnswer answer)
        => answer.Units.Count(u => u.Alliance == 3 && MineralTypes.Contains(u.Type));

    public static int AnswerNeutralGas(MapAnswer answer)
        => answer.Units.Count(u => u.Alliance == 3 && GasTypes.Contains(u.Type));

    /// <summary>Reads <c>MapInfo</c>, <c>Objects</c>, <c>CellAttribute_Pnp</c> and <c>t3SyncHeightMap</c> of a stored map.</summary>
    public static Dictionary<string, byte[]> ReadInnerFiles(string name)
    {
        var files = new Dictionary<string, byte[]>();
        using var archive = MpqArchive.Open(MapPath(name), MpqOpenMode.Read, new MpqOpenOptions());
        foreach (var file in new[] { MapInfo, Objects, Pnp, SyncHeight })
        {
            using var stream = archive.OpenFile(file);
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            files[file] = buffer.ToArray();
        }

        return files;
    }

    /// <summary>Packs the given inner files into MPQ bytes.</summary>
    public static byte[] BuildMpq(IReadOnlyDictionary<string, byte[]> files)
    {
        var bytes = new MemoryStream();
        using (var mpq = MpqArchive.Create(bytes, MpqArchiveCreateOptions.Default, true))
        {
            foreach (var (name, data) in files)
            {
                mpq.AddFile(name, new MemoryStream(data), new MpqAddFileOptions());
            }

            mpq.Flush();
        }

        return bytes.ToArray();
    }

    /// <summary>Rebuilds a stored map where <paramref name="change"/> may replace or remove (null) each inner file.</summary>
    public static byte[] RebuildMap(string name, Func<string, byte[], byte[]?> change)
    {
        var changed = new Dictionary<string, byte[]>();
        foreach (var (file, data) in ReadInnerFiles(name))
        {
            if (change(file, data) is { } replaced)
            {
                changed[file] = replaced;
            }
        }

        return BuildMpq(changed);
    }

    /// <summary>Offset of the four playable area integers in a version 39 <c>MapInfo</c>.</summary>
    public static int PlayableAreaOffset(byte[] mapInfo)
    {
        var offset = 32;
        for (var i = BitConverter.ToInt32(mapInfo, 28); i > 0; i--)
        {
            offset = Array.IndexOf(mapInfo, (byte)0, offset) + 1;
        }

        offset += 9;
        for (var i = 0; i < 2; i++)
        {
            offset = Array.IndexOf(mapInfo, (byte)0, offset) + 1;
        }

        return offset;
    }
}
