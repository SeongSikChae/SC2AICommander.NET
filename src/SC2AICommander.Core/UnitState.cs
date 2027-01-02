namespace SC2AICommander.Core;

/// <summary>One unit, which may be a building or a resource. Null is "not known".</summary>
public sealed record UnitState
{
    private readonly IReadOnlyList<UnitOrderState>? _orders;

    /// <summary>The lower 32 bits of the API tag, the same number tracker events use.</summary>
    public required uint Tag { get; init; }

    /// <summary>The tag to give SC2 for a unit that is in the current observation.</summary>
    public ulong? ApiTag { get; init; }

    public required int Type { get; init; }

    /// <summary>The player number of the owner. Neutral is 16.</summary>
    public required int Owner { get; init; }

    public required bool IsCompleted { get; init; }

    public required bool HasBeenCompleted { get; init; }

    /// <summary>The construction or summoning progress, from 0 to 1.</summary>
    public float? BuildProgress { get; init; }

    public MapPoint? Position { get; init; }

    public required int LastSeenLoop { get; init; }

    public required LastSeenPlace LastSeenPlace { get; init; }

    public Vitals? Vitals { get; init; }

    public IReadOnlyList<UnitOrderState>? Orders
    {
        get => _orders;
        init => _orders = value is null ? null : Array.AsReadOnly(value.ToArray());
    }

    public bool? IsPowered { get; init; }

    public uint? AddOnTag { get; init; }

    public int? AssignedHarvesters { get; init; }

    public int? IdealHarvesters { get; init; }
}
