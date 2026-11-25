using SC2AICommander.GameData.Tests.TestData;

namespace SC2AICommander.GameData.Tests;

[TestClass]
public sealed class TechTreeTests
{
    private static readonly GameDataTable Table = GameDataTable.Default;

    [TestMethod]
    public void UnitTechFieldsMatchFile()
    {
        Assert.HasCount(RawGameData.Units.Count, Table.Units);
        for (var i = 0; i < RawGameData.Units.Count; i++)
        {
            var raw = RawGameData.Units[i];
            var u = Table.GetUnit(i)!;
            var m = $"unit {i}";
            Assert.AreEqual(ExpectedRace(RawGameData.String(raw, "race")), u.Race, m);
            Assert.AreEqual(RawGameData.Int(raw, "mineral_cost") ?? 0, u.MineralCost, m);
            Assert.AreEqual(RawGameData.Int(raw, "vespene_cost") ?? 0, u.VespeneCost, m);
            Assert.AreEqual(RawGameData.Double(raw, "food_required") ?? 0.0, u.FoodRequired, m);
            Assert.AreEqual(RawGameData.Double(raw, "food_provided") ?? 0.0, u.FoodProvided, m);
            Assert.AreEqual(RawGameData.Double(raw, "build_time") ?? 0.0, u.BuildTime, m);
            Assert.AreEqual(NullIfZero(RawGameData.Int(raw, "ability_id")), u.ProducingAbilityId, m);
            Assert.AreEqual(NullIfZero(RawGameData.Int(raw, "tech_requirement")), u.TechRequirement, m);
            Assert.AreEqual(RawGameData.Bool(raw, "require_attached") ?? false, u.RequireAttached, m);
            CollectionAssert.AreEqual(RawGameData.IntArray(raw, "tech_alias") ?? [], u.TechAliases.ToArray(), m);
            Assert.AreEqual(NullIfZero(RawGameData.Int(raw, "unit_alias")), u.UnitAlias, m);
        }

        var marine = Table.FindUnit("Marine")!;
        Assert.AreEqual(UnitRace.Terran, marine.Race);
        Assert.AreEqual(50, marine.MineralCost);
        Assert.AreEqual(0, marine.VespeneCost);
        Assert.AreEqual(1.0, marine.FoodRequired);
        Assert.AreEqual(400.0, marine.BuildTime);
        Assert.AreEqual(560, marine.ProducingAbilityId);
        Assert.IsNull(marine.TechRequirement);

        var zergling = Table.FindUnit("Zergling")!;
        Assert.AreEqual(UnitRace.Zerg, zergling.Race);
        Assert.AreEqual(25, zergling.MineralCost);
        Assert.AreEqual(0.5, zergling.FoodRequired);
        Assert.AreEqual(384.0, zergling.BuildTime);
        Assert.AreEqual(1343, zergling.ProducingAbilityId);
        Assert.AreEqual(89, zergling.TechRequirement);
        Assert.IsFalse(zergling.RequireAttached);

        var tank = Table.FindUnit("SiegeTank")!;
        Assert.AreEqual(5, tank.TechRequirement);
        Assert.IsTrue(tank.RequireAttached);

        var depot = Table.FindUnit("SupplyDepot")!;
        Assert.AreEqual(8.0, depot.FoodProvided);
        Assert.IsNull(depot.UnitAlias);

        CollectionAssert.AreEqual(new[] { 86 }, Table.FindUnit("Lair")!.TechAliases.ToArray());
        Assert.AreEqual(19, Table.FindUnit("SupplyDepotLowered")!.UnitAlias);
    }

    [TestMethod]
    public void UpgradeResearchFieldsMatchFile()
    {
        Assert.HasCount(RawGameData.Upgrades.Count, Table.Upgrades);
        for (var i = 0; i < RawGameData.Upgrades.Count; i++)
        {
            var raw = RawGameData.Upgrades[i];
            var u = Table.GetUpgrade(i)!;
            var m = $"upgrade {i}";
            Assert.AreEqual(RawGameData.Int(raw, "mineral_cost") ?? 0, u.MineralCost, m);
            Assert.AreEqual(RawGameData.Int(raw, "vespene_cost") ?? 0, u.VespeneCost, m);
            Assert.AreEqual(RawGameData.Double(raw, "research_time") ?? 0.0, u.ResearchTime, m);
            Assert.AreEqual(NullIfZero(RawGameData.Int(raw, "ability_id")), u.ResearchAbilityId, m);
        }

        var stim = Table.FindUpgrade("Stimpack")!;
        Assert.AreEqual(100, stim.MineralCost);
        Assert.AreEqual(100, stim.VespeneCost);
        Assert.AreEqual(2240.0, stim.ResearchTime);
        Assert.AreEqual(730, stim.ResearchAbilityId);

        var weapons = Table.FindUpgrade("TerranInfantryWeaponsLevel1")!;
        Assert.AreEqual(100, weapons.MineralCost);
        Assert.AreEqual(100, weapons.VespeneCost);
        Assert.AreEqual(2560.0, weapons.ResearchTime);
        Assert.AreEqual(652, weapons.ResearchAbilityId);
    }

    private static UnitRace ExpectedRace(string? s) => s switch
    {
        null or "NoRace" => UnitRace.None,
        "Terran" => UnitRace.Terran,
        "Zerg" => UnitRace.Zerg,
        "Protoss" => UnitRace.Protoss,
        "Random" => UnitRace.Random,
        _ => throw new InvalidOperationException(s),
    };

    private static int? NullIfZero(int? v) => v is null or 0 ? null : v;
}
