using System.Globalization;
using System.Text;
using SC2AICommander.Core;
using SC2APIProtocol;

namespace SC2AICommander.Observations.Tests;

/// <summary>
/// Runs the code that makes game states on the inputs of a math model oracle and writes its outputs in the line
/// format of that oracle.
/// </summary>
[TestClass]
public sealed class OracleAdapterTests
{
    [TestMethod]
    public void WriteOutputs()
    {
        var id = Environment.GetEnvironmentVariable("ORACLE_ID");
        var input = Environment.GetEnvironmentVariable("ORACLE_INPUT");
        var output = Environment.GetEnvironmentVariable("ORACLE_OUTPUT");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(input) || string.IsNullOrEmpty(output))
        {
            Assert.Inconclusive("Set ORACLE_ID, ORACLE_INPUT and ORACLE_OUTPUT to judge with an oracle.");
        }

        Func<string, string> run = id switch
        {
            "R11-R1" => ReadSightings,
            "R11-R2" => line => List(UnitMemoryRules.NextOwn(ReadStep(line)), Show),
            "R11-R3" => line => List(UnitMemoryRules.NextOthers(ReadStep(line)), Show),
            "R11-R4" => ReadSnapshots,
            "R01-R4" => Changes,
            "R04-R6" => Expansions,
            _ => throw new ArgumentException($"No adapter for {id}."),
        };
        File.WriteAllText(
            output, string.Concat(File.ReadLines(input).Select(line => run(line) + "\n")), new UTF8Encoding(false));
    }

    // <opponent>|<own>|<others>|<linked>|<dead>|<lines>
    private static string ReadSightings(string line)
    {
        var parts = line.Split('|');
        var raw = new ObservationRaw
        {
            Units = { Items(parts[5], ReadUnitLine) },
            Event = new Event { DeadUnits = { Items(parts[4], Tag) } },
        };
        var sightings = UnitMemoryRules.ReadSightings(raw, ReadMemory(parts[1], parts[2], parts[3]), Number(parts[0]));
        return string.Join(
            '|', List(sightings.Dead, Text), List(sightings.Shown, Show), List(sightings.Snapshots, Show));
    }

    private static string ReadSnapshots(string line)
    {
        var reading = UnitMemoryRules.ReadSnapshots(ReadStep(line));
        return string.Join(
            '|',
            List(reading.Pairs, pair => $"{pair.Tag} {pair.Snapshot}"),
            List(reading.Linked, Text),
            List(reading.Unidentified, Show));
    }

    // <loop>|<visible>|<own>|<others>|<linked>|<dead>|<shown>|<snapshots>
    private static MemoryStep ReadStep(string line)
    {
        var parts = line.Split('|');
        var visible = Items(parts[1], cell =>
        {
            var values = cell.Split(' ');
            return (X: Number(values[0]), Y: Number(values[1]));
        }).ToHashSet();
        var width = visible.Select(cell => cell.X + 1).DefaultIfEmpty(1).Max();
        var height = visible.Select(cell => cell.Y + 1).DefaultIfEmpty(1).Max();
        var cells = new CellVisibility[width * height];
        foreach (var (x, y) in visible)
        {
            cells[(y * width) + x] = CellVisibility.Visible;
        }

        var sightings = new Sightings(
            [.. Items(parts[5], value => uint.Parse(value, CultureInfo.InvariantCulture))],
            [
                .. Items(parts[6], value =>
                {
                    var v = value.Split(' ');
                    return new Sighting(
                        uint.Parse(v[0], CultureInfo.InvariantCulture), ReadSide(v[1]), Number(v[2]), Number(v[3]),
                        v[4] == "1", Fraction(v[5]), Fraction(v[6]));
                }),
            ],
            [
                .. Items(parts[7], value =>
                {
                    var v = value.Split(' ');
                    return new SnapshotSighting(
                        Tag(v[0]), ReadSide(v[1]), Number(v[2]), v[3] == "1", Fraction(v[4]), Fraction(v[5]));
                }),
            ]);
        return new MemoryStep(
            Number(parts[0]),
            new Grid<CellVisibility>(width, height, cells),
            ReadMemory(parts[2], parts[3], parts[4]),
            sightings);
    }

    private static UnitMemory ReadMemory(string own, string others, string linked) => new(
        [.. Items(own, ReadLiveUnit)],
        [
            .. Items(others, value =>
            {
                var v = value.Split(' ');
                return new RememberedUnit(
                    uint.Parse(v[0], CultureInfo.InvariantCulture), ReadSide(v[1]), Number(v[2]), Number(v[3]),
                    v[4] == "1", Fraction(v[5]), Fraction(v[6]), Number(v[7]),
                    Enum.Parse<LastSeenPlace>(v[8], ignoreCase: true));
            }),
        ],
        [.. Items(linked, Tag)]);

    // <tag> <type> <owner> <complete>
    private static LiveUnit ReadLiveUnit(string value)
    {
        var v = value.Split(' ');
        return new LiveUnit(
            uint.Parse(v[0], CultureInfo.InvariantCulture), Number(v[1]), Number(v[2]), v[3] == "1");
    }

    // <tag> <display> <side> <type> <owner> <progress> <x> <y>
    private static Unit ReadUnitLine(string value)
    {
        var v = value.Split(' ');
        var unit = new Unit
        {
            Tag = Tag(v[0]),
            DisplayType = Enum.Parse<DisplayType>(v[1], ignoreCase: true),
            Alliance = ReadSide(v[2]) switch
            {
                Side.Own => Alliance.Self,
                Side.Enemy => Alliance.Enemy,
                _ => Alliance.Neutral,
            },
            UnitType = (uint)Number(v[3]),
            Owner = Number(v[4]),
            Pos = new Point { X = (float)Fraction(v[6]), Y = (float)Fraction(v[7]) },
        };
        if (v[5] != "none")
        {
            unit.BuildProgress = (float)Fraction(v[5]);
        }

        return unit;
    }

    // <before units>|<after units>
    private static string Changes(string line)
    {
        var parts = line.Split('|');
        var changes = UnitChanges.Between(State(parts[0]), State(parts[1]));
        return string.Join('|', List(changes.Created, Text), List(changes.Died, Text), List(changes.Completed, Text));
    }

    // Owner 1 goes to the own list, 16 to the neutral one and any other to the enemy one.
    private static GameState State(string units)
    {
        var lists = Items(units, ReadLiveUnit)
            .Select(unit => new UnitState
            {
                Tag = unit.Tag,
                Type = unit.Type,
                Owner = unit.Owner,
                IsCompleted = unit.IsComplete,
                HasBeenCompleted = unit.IsComplete,
                LastSeenLoop = 0,
                LastSeenPlace = LastSeenPlace.Unchecked,
            })
            .ToLookup(unit => unit.Owner switch { 1 => Side.Own, 16 => Side.Neutral, _ => Side.Enemy });
        var grid = new Grid<bool>(1, 1, [false]);
        return new GameState
        {
            GameLoop = 0,
            OwnRace = PlayerRace.Unknown,
            EnemyRace = PlayerRace.Unknown,
            OwnUnits = [.. lists[Side.Own]],
            EnemyUnits = [.. lists[Side.Enemy]],
            NeutralUnits = [.. lists[Side.Neutral]],
            UnidentifiedEnemies = [],
            UnidentifiedNeutrals = [],
            FinishedUpgrades = new HashSet<int>(),
            Map = new GameMap
            {
                PlayableArea = new MapRect(0, 0, 1, 1),
                Pathing = grid,
                Placement = grid,
                TerrainHeight = new Grid<float>(1, 1, [0]),
                EnemyStartLocations = [],
                Expansions = [],
            },
        };
    }

    // <width> <height> <cells>|<groups of resources in half cells, separated by />
    private static string Expansions(string line)
    {
        var parts = line.Split('|');
        var grid = parts[0].Split(' ');
        var placement = new Grid<bool>(Number(grid[0]), Number(grid[1]), [.. grid[2].Select(cell => cell == '1')]);
        IReadOnlyList<IReadOnlyList<Resource>> groups = parts[1] == "-"
            ? []
            : [
                .. parts[1].Split('/').Select(group => (IReadOnlyList<Resource>)
                [
                    .. Items(group, value =>
                    {
                        var v = value.Split(' ');
                        return new Resource(
                            Enum.Parse<ResourceKind>(v[0], ignoreCase: true),
                            new MapPoint(Number(v[1]) / 2.0, Number(v[2]) / 2.0));
                    }),
                ]),
            ];
        return List(
            ExpansionLocator.Locate(placement, groups),
            place => place is { } center ? $"{(int)(center.X * 2)} {(int)(center.Y * 2)}" : "none");
    }

    private static IEnumerable<T> Items<T>(string list, Func<string, T> read) =>
        list == "-" ? [] : list.Split(';').Select(read);

    private static string List<T>(IReadOnlyList<T> items, Func<T, string> show) =>
        items.Count == 0 ? "-" : string.Join(';', items.Select(show));

    private static int Number(string value) => int.Parse(value, CultureInfo.InvariantCulture);

    private static ulong Tag(string value) => ulong.Parse(value, CultureInfo.InvariantCulture);

    private static string Text<T>(T value) => Convert.ToString(value, CultureInfo.InvariantCulture)!;

    private static Side ReadSide(string value) => Enum.Parse<Side>(value, ignoreCase: true);

    // The positions and progresses of the oracles are exact binary fractions.
    private static double Fraction(string value)
    {
        var parts = value.Split('/');
        return double.Parse(parts[0], CultureInfo.InvariantCulture)
            / double.Parse(parts[1], CultureInfo.InvariantCulture);
    }

    private static string ShowFraction(double value)
    {
        var denominator = 1L;
        while (value * denominator != Math.Floor(value * denominator))
        {
            denominator *= 2;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{(long)(value * denominator)}/{denominator}");
    }

    private static string Lower<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();

    private static string Flag(bool value) => value ? "1" : "0";

    private static string Show(LiveUnit unit) => $"{unit.Tag} {unit.Type} {unit.Owner} {Flag(unit.IsComplete)}";

    private static string Show(RememberedUnit unit) =>
        $"{unit.Tag} {Lower(unit.Side)} {unit.Type} {unit.Owner} {Flag(unit.IsComplete)} "
        + $"{ShowFraction(unit.X)} {ShowFraction(unit.Y)} {unit.Seen} {Lower(unit.Place)}";

    private static string Show(Sighting unit) =>
        $"{unit.Tag} {Lower(unit.Side)} {unit.Type} {unit.Owner} {Flag(unit.IsComplete)} "
        + $"{ShowFraction(unit.X)} {ShowFraction(unit.Y)}";

    private static string Show(SnapshotSighting snapshot) =>
        $"{snapshot.Tag} {Lower(snapshot.Side)} {snapshot.Type} {Flag(snapshot.IsComplete)} "
        + $"{ShowFraction(snapshot.X)} {ShowFraction(snapshot.Y)}";
}
