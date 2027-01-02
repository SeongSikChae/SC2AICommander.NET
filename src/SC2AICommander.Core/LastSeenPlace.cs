namespace SC2AICommander.Core;

/// <summary>What is known about the place where an enemy or neutral unit was last shown.</summary>
public enum LastSeenPlace
{
    /// <summary>
    /// The unit is shown now, or the place has not been in view since and no snapshot there was the unit's.
    /// </summary>
    Unchecked = 0,

    /// <summary>A snapshot of the unit stands there.</summary>
    Snapshot = 1,

    /// <summary>
    /// The place was in view without the unit, or the snapshot there is gone or is another unit's. It stays so until
    /// the unit is shown again.
    /// </summary>
    Empty = 2,
}
