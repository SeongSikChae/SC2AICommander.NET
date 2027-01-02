namespace SC2AICommander.GameData;

/// <summary>Definition of one unit type.</summary>
public sealed class UnitTypeData
{
    internal UnitTypeData(
        int id, string name, bool available, UnitRace race, int mineralCost, int vespeneCost,
        double foodRequired, double foodProvided, double buildTime, int? producingAbilityId,
        int? techRequirement, bool requireAttached, int[] techAliases, int? unitAlias, bool hasMinerals,
        bool hasVespene)
    {
        Id = id;
        Name = name;
        Available = available;
        Race = race;
        MineralCost = mineralCost;
        VespeneCost = vespeneCost;
        FoodRequired = foodRequired;
        FoodProvided = foodProvided;
        BuildTime = buildTime;
        ProducingAbilityId = producingAbilityId;
        TechRequirement = techRequirement;
        RequireAttached = requireAttached;
        TechAliases = (int[])techAliases.Clone();
        UnitAlias = unitAlias;
        HasMinerals = hasMinerals;
        HasVespene = hasVespene;
    }

    public int Id { get; }

    public string Name { get; }

    public bool Available { get; }

    public UnitRace Race { get; }

    public int MineralCost { get; }

    public int VespeneCost { get; }

    public double FoodRequired { get; }

    public double FoodProvided { get; }

    public double BuildTime { get; }

    public int? ProducingAbilityId { get; }

    public int? TechRequirement { get; }

    public bool RequireAttached { get; }

    public IReadOnlyList<int> TechAliases { get; }

    /// <summary>Base unit id of a variant unit (for example SupplyDepotLowered to SupplyDepot); null for base units.</summary>
    public int? UnitAlias { get; }

    /// <summary>Holds minerals, as a mineral field does.</summary>
    public bool HasMinerals { get; }

    /// <summary>Holds vespene, as a geyser and the gas building on it do.</summary>
    public bool HasVespene { get; }
}
