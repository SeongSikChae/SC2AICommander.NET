namespace SC2AICommander.Core;

/// <summary>Health, shield and energy of a unit.</summary>
public sealed record Vitals
{
    public required float Health { get; init; }

    public required float HealthMax { get; init; }

    public required float Shield { get; init; }

    public required float ShieldMax { get; init; }

    public required float Energy { get; init; }

    public required float EnergyMax { get; init; }
}
