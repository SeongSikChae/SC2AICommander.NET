namespace SC2AICommander.GameData;

/// <summary>Definition of one upgrade.</summary>
public sealed class UpgradeData
{
    internal UpgradeData(int id, string name, int mineralCost, int vespeneCost, double researchTime, int? researchAbilityId)
    {
        Id = id;
        Name = name;
        MineralCost = mineralCost;
        VespeneCost = vespeneCost;
        ResearchTime = researchTime;
        ResearchAbilityId = researchAbilityId;
    }

    public int Id { get; }

    public string Name { get; }

    public int MineralCost { get; }

    public int VespeneCost { get; }

    public double ResearchTime { get; }

    public int? ResearchAbilityId { get; }
}
