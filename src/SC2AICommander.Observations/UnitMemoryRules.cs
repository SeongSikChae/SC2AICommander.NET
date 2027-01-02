using SC2AICommander.Core;
using SC2APIProtocol;

namespace SC2AICommander.Observations;

/// <summary>What was read from an observation, together with the memory before it.</summary>
internal sealed class MemoryStep(int loop, Grid<CellVisibility> visibility, UnitMemory memory, Sightings sightings)
{
    private readonly HashSet<uint> _dead = [.. sightings.Dead];
    private readonly HashSet<uint> _shown = [.. sightings.Shown.Select(unit => unit.Tag)];

    public int Loop { get; } = loop;

    public Grid<CellVisibility> Visibility { get; } = visibility;

    public UnitMemory Memory { get; } = memory;

    public Sightings Sightings { get; } = sightings;

    public bool IsDead(uint tag) => _dead.Contains(tag);

    /// <summary>Neither shown nor reported dead.</summary>
    public bool IsUnseen(uint tag) => !_dead.Contains(tag) && !_shown.Contains(tag);
}

/// <summary>
/// The rules that carry the memory of units from one observation to the next: <c>R11-R1</c> to <c>R11-R4</c> of the
/// math model.
/// </summary>
internal static class UnitMemoryRules
{
    /// <summary><c>R11-R1</c>: picks the dead tags, the shown units and the snapshots.</summary>
    public static Sightings ReadSightings(ObservationRaw raw, UnitMemory memory, int opponent)
    {
        var own = memory.Own.ToDictionary(unit => unit.Tag);
        var others = memory.Others.ToDictionary(unit => unit.Tag);
        var lines = raw.Units.Select(ReadLine).OfType<UnitLine>().ToList();

        int OwnerOf(UnitLine line)
        {
            if (line.Side != Side.Enemy || line.Owner != 0)
            {
                return line.Owner;
            }

            return others.TryGetValue(UnitTag(line.Tag), out var known) && known.Side == Side.Enemy
                ? known.Owner
                : opponent;
        }

        bool IsComplete(UnitLine line)
        {
            if (line.Progress is { } progress)
            {
                return progress >= 1;
            }

            var tag = UnitTag(line.Tag);
            if (others.TryGetValue(tag, out var other))
            {
                return other.IsComplete;
            }

            return !own.TryGetValue(tag, out var unit) || unit.IsComplete;
        }

        return new Sightings(
            [.. (raw.Event?.DeadUnits ?? []).Select(UnitTag).Distinct().Order()],
            [
                .. lines.Where(line => IsShownUnit(line.Display, line.Tag))
                    .DistinctBy(line => UnitTag(line.Tag))
                    .Select(line => new Sighting(
                        UnitTag(line.Tag), line.Side, line.Type, OwnerOf(line), IsComplete(line), line.X, line.Y))
                    .OrderBy(unit => unit.Tag),
            ],
            [
                .. lines.Where(line => IsSnapshot(line.Display, line.Tag))
                    .DistinctBy(line => line.Tag)
                    .Select(line => new SnapshotSighting(
                        line.Tag, line.Side, line.Type, line.Progress is not { } progress || progress >= 1,
                        line.X, line.Y))
                    .OrderBy(snapshot => snapshot.Tag),
            ]);
    }

    /// <summary><c>R11-R2</c>: the live own units.</summary>
    public static IReadOnlyList<LiveUnit> NextOwn(MemoryStep step) =>
    [
        .. step.Memory.Own.Where(unit => step.IsUnseen(unit.Tag))
            .Concat(step.Sightings.Shown.Where(unit => unit.Side == Side.Own && !step.IsDead(unit.Tag))
                .Select(unit => new LiveUnit(unit.Tag, unit.Type, unit.Owner, unit.IsComplete)))
            .OrderBy(unit => unit.Tag),
    ];

    /// <summary><c>R11-R3</c>: the known enemy and neutral units.</summary>
    public static IReadOnlyList<RememberedUnit> NextOthers(MemoryStep step) =>
    [
        .. step.Memory.Others.Where(unit => step.IsUnseen(unit.Tag))
            .Select(unit => Keep(step, unit))
            .OfType<RememberedUnit>()
            .Concat(step.Sightings.Shown.Where(unit => unit.Side != Side.Own && !step.IsDead(unit.Tag))
                .Select(unit => new RememberedUnit(
                    unit.Tag, unit.Side, unit.Type, unit.Owner, unit.IsComplete, unit.X, unit.Y, step.Loop,
                    LastSeenPlace.Unchecked)))
            .OrderBy(unit => unit.Tag),
    ];

    /// <summary><c>R11-R4</c>: which unit each snapshot belongs to.</summary>
    public static SnapshotReading ReadSnapshots(MemoryStep step)
    {
        var unseen = step.Memory.Others.Where(unit => step.IsUnseen(unit.Tag)).ToList();
        var linkedBefore = step.Memory.Linked.ToHashSet();
        var explained = step.Sightings.Snapshots.ToLookup(
            snapshot => linkedBefore.Contains(snapshot.Tag) || unseen.Any(unit => StandsFor(step, snapshot, unit)));
        return new SnapshotReading(
            [
                .. unseen.Select(unit => SnapshotOf(step, unit) is { } snapshot
                        ? new SnapshotPair(unit.Tag, snapshot.Tag)
                        : null)
                    .OfType<SnapshotPair>()
                    .OrderBy(pair => pair.Tag),
            ],
            [.. explained[true].Select(snapshot => snapshot.Tag)],
            [.. explained[false]]);
    }

    /// <summary>The part of a reported tag that tracker events use as well.</summary>
    public static uint UnitTag(ulong tag) => (uint)tag;

    /// <summary>Whether a line shows a unit under its own tag.</summary>
    public static bool IsShownUnit(DisplayType display, ulong tag) =>
        tag != 0 && display is DisplayType.Visible or DisplayType.Hidden;

    public static bool IsSnapshot(DisplayType display, ulong tag) => tag != 0 && display == DisplayType.Snapshot;

    // An allied line has no side here: a game of two players has none.
    private static UnitLine? ReadLine(Unit unit)
    {
        Side? side = unit.Alliance switch
        {
            Alliance.Self => Side.Own,
            Alliance.Enemy => Side.Enemy,
            Alliance.Neutral => Side.Neutral,
            _ => null,
        };
        return side is { } known
            ? new UnitLine(
                unit.Tag, unit.DisplayType, known, (int)unit.UnitType, unit.Owner,
                unit.HasBuildProgress ? unit.BuildProgress : null, unit.Pos.X, unit.Pos.Y)
            : null;
    }

    // What stays of a unit that is neither shown nor dead. Null drops it.
    private static RememberedUnit? Keep(MemoryStep step, RememberedUnit unit)
    {
        if (SnapshotOf(step, unit) is { } snapshot)
        {
            return unit with { Type = snapshot.Type, IsComplete = snapshot.IsComplete, Place = LastSeenPlace.Snapshot };
        }

        if (unit.Place == LastSeenPlace.Snapshot && unit.Side == Side.Neutral)
        {
            return null;
        }

        return unit.Place == LastSeenPlace.Snapshot || IsInView(step.Visibility, unit)
            ? unit with { Place = LastSeenPlace.Empty }
            : unit;
    }

    private static bool IsInView(Grid<CellVisibility> visibility, RememberedUnit unit)
    {
        var x = (int)Math.Floor(unit.X);
        var y = (int)Math.Floor(unit.Y);
        return x >= 0 && y >= 0 && x < visibility.Width && y < visibility.Height
            && visibility[x, y] == CellVisibility.Visible;
    }

    // At most one snapshot stands at a place of one side.
    private static SnapshotSighting? SnapshotOf(MemoryStep step, RememberedUnit unit) =>
        step.Sightings.Snapshots.FirstOrDefault(snapshot => StandsFor(step, snapshot, unit));

    private static bool IsAt(SnapshotSighting snapshot, RememberedUnit unit) =>
        snapshot.Side == unit.Side && snapshot.X == unit.X && snapshot.Y == unit.Y;

    // The snapshot stands at the unit's place, and of the unseen units remembered there whose place is not empty,
    // this one was seen last. Of several seen last at the same loop, it shows those of its type.
    private static bool StandsFor(MemoryStep step, SnapshotSighting snapshot, RememberedUnit unit) =>
        IsAt(snapshot, unit)
        && unit.Place != LastSeenPlace.Empty
        && step.Memory.Others.All(other =>
            !IsAt(snapshot, other)
            || other.Place == LastSeenPlace.Empty
            || !step.IsUnseen(other.Tag)
            || (other.Seen <= unit.Seen
                && (snapshot.Type == unit.Type || other.Seen != unit.Seen || other.Tag == unit.Tag)));
}
