namespace SC2AICommander.Core;

/// <summary>An order a unit is carrying out or has queued.</summary>
public sealed record UnitOrderState
{
    public required int AbilityId { get; init; }

    /// <summary>Zero for a queued order. Orders that morph or build an add-on stay at zero while they run.</summary>
    public required float Progress { get; init; }
}
