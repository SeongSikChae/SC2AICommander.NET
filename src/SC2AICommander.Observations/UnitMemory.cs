using SC2AICommander.Core;
using SC2APIProtocol;

namespace SC2AICommander.Observations;

/// <summary>Whose unit it is, seen from the observing player.</summary>
internal enum Side
{
    Own,
    Enemy,
    Neutral,
}

/// <summary>A live unit of the observing player.</summary>
internal sealed record LiveUnit(uint Tag, int Type, int Owner, bool IsComplete);

/// <summary>An enemy or neutral unit as it was last shown.</summary>
/// <param name="Seen">The game loop of the observation that showed it last.</param>
internal sealed record RememberedUnit(
    uint Tag, Side Side, int Type, int Owner, bool IsComplete, double X, double Y, int Seen, LastSeenPlace Place);

/// <summary>The units known after an observation. The unit lists are in ascending tag order.</summary>
/// <param name="Linked">The tags of the standing snapshots whose unit is known.</param>
internal sealed record UnitMemory(
    IReadOnlyList<LiveUnit> Own, IReadOnlyList<RememberedUnit> Others, IReadOnlyList<ulong> Linked)
{
    public static UnitMemory Empty { get; } = new([], [], []);
}

/// <summary>One unit line of an observation, as the game reports it.</summary>
/// <param name="Progress">Null when the line has none, as some hidden units do.</param>
internal sealed record UnitLine(
    ulong Tag, DisplayType Display, Side Side, int Type, int Owner, float? Progress, double X, double Y);

/// <summary>A unit an observation shows under its own tag.</summary>
internal sealed record Sighting(uint Tag, Side Side, int Type, int Owner, bool IsComplete, double X, double Y);

/// <summary>What an observation still shows of a unit out of view. The tag is not the tag of that unit.</summary>
internal sealed record SnapshotSighting(ulong Tag, Side Side, int Type, bool IsComplete, double X, double Y);

/// <summary>The parts of one observation that the memory follows, each list in ascending order.</summary>
internal sealed record Sightings(
    IReadOnlyList<uint> Dead, IReadOnlyList<Sighting> Shown, IReadOnlyList<SnapshotSighting> Snapshots);

/// <summary>A remembered unit that is not shown, and the snapshot that stands for it.</summary>
internal sealed record SnapshotPair(uint Tag, ulong Snapshot);

/// <summary>Which unit each snapshot belongs to.</summary>
internal sealed record SnapshotReading(
    IReadOnlyList<SnapshotPair> Pairs,
    IReadOnlyList<ulong> Linked,
    IReadOnlyList<SnapshotSighting> Unidentified);
