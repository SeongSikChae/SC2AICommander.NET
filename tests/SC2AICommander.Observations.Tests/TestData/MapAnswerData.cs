using System.Text.Json;
using SC2APIProtocol;

namespace SC2AICommander.Observations.Tests.TestData;

/// <summary>A unit of the first observation in a SC2 API answer.</summary>
internal sealed record AnswerUnit(int Type, Alliance Alliance, float X, float Y);

/// <summary>The SC2 API answer saved for a ladder map. The grids are kept packed as SC2 sends them.</summary>
internal sealed class MapAnswerData
{
    public static readonly string[] Names =
        ["AcropolisLE", "EphemeronLE", "TritonLE", "WintersGateLE", "WorldofSleepersLE"];

    public required int Width { get; init; }

    public required int Height { get; init; }

    /// <summary>The playable area as minimum x and y, maximum x and y.</summary>
    public required int[] Playable { get; init; }

    public required IReadOnlyList<(float X, float Y)> EnemyStarts { get; init; }

    public required byte[] Pathing { get; init; }

    public required byte[] Placement { get; init; }

    public required byte[] TerrainHeight { get; init; }

    public required IReadOnlyList<AnswerUnit> Units { get; init; }

    public static MapAnswerData Read(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "MapAnswers", name + ".json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        byte[] Grid(string grid) => Convert.FromBase64String(root.GetProperty(grid).GetProperty("data").GetString()!);

        return new MapAnswerData
        {
            Width = root.GetProperty("size")[0].GetInt32(),
            Height = root.GetProperty("size")[1].GetInt32(),
            Playable = [.. root.GetProperty("playable").EnumerateArray().Select(value => value.GetInt32())],
            EnemyStarts =
            [
                .. root.GetProperty("enemy_starts").EnumerateArray()
                    .Select(point => (point[0].GetSingle(), point[1].GetSingle())),
            ],
            Pathing = Grid("pathing"),
            Placement = Grid("placement"),
            TerrainHeight = Grid("height"),
            Units =
            [
                .. root.GetProperty("units").EnumerateArray().Select(unit => new AnswerUnit(
                    unit.GetProperty("type").GetInt32(),
                    (Alliance)unit.GetProperty("alliance").GetInt32(),
                    unit.GetProperty("x").GetSingle(),
                    unit.GetProperty("y").GetSingle())),
            ],
        };
    }

    public ResponseGameInfo GameInfo()
    {
        var info = Messages.GameInfo(Width, Height);
        var start = info.StartRaw;
        start.PlayableArea = new RectangleI
        {
            P0 = new PointI { X = Playable[0], Y = Playable[1] },
            P1 = new PointI { X = Playable[2], Y = Playable[3] },
        };
        start.PathingGrid = Messages.Image(Width, Height, 1, Pathing);
        start.PlacementGrid = Messages.Image(Width, Height, 1, Placement);
        start.TerrainHeight = Messages.Image(Width, Height, 8, TerrainHeight);
        start.StartLocations.Clear();
        start.StartLocations.Add(EnemyStarts.Select(point => new Point2D { X = point.X, Y = point.Y }));
        return info;
    }
}
