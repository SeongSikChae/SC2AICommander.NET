using SC2AICommander.GameData.Tests.TestData;

namespace SC2AICommander.GameData.Tests;

[TestClass]
public sealed class ReplayNameTests
{
    private static readonly GameDataTable Table = GameDataTable.Default;

    [TestMethod]
    public void AllTrackerUnitNamesMapToIds()
    {
        Assert.HasCount(64, TrackerNames.Units);
        foreach (var name in TrackerNames.Units)
        {
            var unit = Table.FindUnit(name);
            Assert.IsNotNull(unit, name);
            Assert.AreEqual(name, unit.Name);
        }

        Assert.AreEqual(48, Table.FindUnit("Marine")!.Id);
        Assert.AreEqual(45, Table.FindUnit("SCV")!.Id);
        Assert.AreEqual(18, Table.FindUnit("CommandCenter")!.Id);
        Assert.AreEqual(47, Table.FindUnit("SupplyDepotLowered")!.Id);
    }

    [TestMethod]
    public void TrackerUpgradeNamesInFileMapToIds()
    {
        Assert.HasCount(11, TrackerNames.Upgrades);
        var inFile = RawGameData.Upgrades
            .Select(u => RawGameData.String(u, "name"))
            .Where(n => !string.IsNullOrEmpty(n))
            .ToHashSet(StringComparer.Ordinal);

        var missing = new List<string>();
        foreach (var name in TrackerNames.Upgrades)
        {
            if (!inFile.Contains(name))
            {
                missing.Add(name);
                continue;
            }

            var upgrade = Table.FindUpgrade(name);
            Assert.IsNotNull(upgrade, name);
            Assert.AreEqual(name, upgrade.Name);
        }

        CollectionAssert.AreEqual(new[] { "SprayTerran" }, missing);
        Assert.AreEqual(15, Table.FindUpgrade("Stimpack")!.Id);
        Assert.AreEqual(7, Table.FindUpgrade("TerranInfantryWeaponsLevel1")!.Id);
    }
}
