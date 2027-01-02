using SC2AICommander.Core;
using SC2AICommander.Observations.Tests.TestData;
using SC2APIProtocol;

namespace SC2AICommander.Observations.Tests;

[TestClass]
public sealed class EconomyAndRaceTests
{
    [TestMethod]
    public void EconomyAndUpgradesAreTheObservationValues()
    {
        var builder = new GameStateBuilder(Messages.GameInfo(), Messages.Me);
        var first = Messages.Observation(8);
        Set(first, 1000, 250, 61, 78, 44, 671.5f, 223.25f);
        first.Observation.RawData.Player.UpgradeIds.Add([15, 7, 120]);
        var second = Messages.Observation(16);
        Set(second, 5, 6, 7, 8, 9, 10.75f, 11.125f);

        var firstState = builder.Apply(first);
        var secondState = builder.Apply(second);

        Assert.AreEqual(
            new Economy
            {
                Minerals = 1000, Vespene = 250, SupplyUsed = 61, SupplyCap = 78, WorkerCount = 44,
                MineralRate = 671.5f, VespeneRate = 223.25f,
            },
            firstState.Economy);
        CollectionAssert.AreEqual(new[] { 7, 15, 120 }, firstState.FinishedUpgrades.Order().ToArray());
        Assert.AreEqual(
            new Economy
            {
                Minerals = 5, Vespene = 6, SupplyUsed = 7, SupplyCap = 8, WorkerCount = 9,
                MineralRate = 10.75f, VespeneRate = 11.125f,
            },
            secondState.Economy);
        Assert.IsEmpty(secondState.FinishedUpgrades);
    }

    [TestMethod]
    [DataRow(
        Race.Random, Race.Zerg, Race.Protoss, null, PlayerRace.Zerg, PlayerRace.Protoss,
        DisplayName = "(1) actual, and requested for the enemy")]
    [DataRow(
        Race.Terran, null, Race.Random, null, PlayerRace.Terran, PlayerRace.Unknown,
        DisplayName = "(2) requested, and random for the enemy")]
    [DataRow(
        Race.Random, null, Race.Terran, Race.Protoss, PlayerRace.Unknown, PlayerRace.Protoss,
        DisplayName = "(3) random, and actual for the enemy")]
    public void RaceComesFromActualThenRequested(
        Race ownRequested, Race? ownActual, Race enemyRequested, Race? enemyActual,
        PlayerRace expectedOwn, PlayerRace expectedEnemy)
    {
        var info = Messages.GameInfo();
        info.PlayerInfo[0] = Messages.Player(Messages.Me, ownRequested, ownActual);
        info.PlayerInfo[1] = Messages.Player(Messages.Opponent, enemyRequested, enemyActual);

        var state = new GameStateBuilder(info, Messages.Me).Apply(Messages.Observation(8));

        Assert.AreEqual(expectedOwn, state.OwnRace);
        Assert.AreEqual(expectedEnemy, state.EnemyRace);
    }

    private static void Set(
        ResponseObservation observation, uint minerals, uint vespene, uint used, uint cap, uint workers,
        float mineralRate, float vespeneRate)
    {
        var common = observation.Observation.PlayerCommon;
        common.Minerals = minerals;
        common.Vespene = vespene;
        common.FoodUsed = used;
        common.FoodCap = cap;
        common.FoodWorkers = workers;
        var score = observation.Observation.Score.ScoreDetails;
        score.CollectionRateMinerals = mineralRate;
        score.CollectionRateVespene = vespeneRate;
    }
}
