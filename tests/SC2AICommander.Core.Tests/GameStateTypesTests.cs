namespace SC2AICommander.Core.Tests;

[TestClass]
public sealed class GameStateTypesTests
{
    [TestMethod]
    public void StateTypesAreInCore()
    {
        var unit = new UnitState
        {
            Tag = 5,
            ApiTag = 0x1_0000_0005,
            Type = 21,
            Owner = 1,
            IsCompleted = true,
            HasBeenCompleted = true,
            BuildProgress = 1,
            Position = new MapPoint(1.5, 2.5),
            LastSeenLoop = 8,
            LastSeenPlace = LastSeenPlace.Unchecked,
            Vitals = new Vitals
            {
                Health = 1, HealthMax = 2, Shield = 3, ShieldMax = 4, Energy = 5, EnergyMax = 6,
            },
            Orders = [new UnitOrderState { AbilityId = 560, Progress = 0.5f }],
            IsPowered = false,
            AddOnTag = 6,
            AssignedHarvesters = 0,
            IdealHarvesters = 0,
        };
        var snapshot = new SnapshotState
        {
            ApiTag = 0x2_0000_0001, Type = 21, IsCompleted = true, Position = new MapPoint(3.5, 4.5),
        };
        var grid = new Grid<bool>(1, 1, [true]);
        var state = new GameState
        {
            GameLoop = 8,
            OwnRace = PlayerRace.Terran,
            EnemyRace = PlayerRace.Unknown,
            OwnUnits = [unit],
            EnemyUnits = [],
            NeutralUnits = [],
            UnidentifiedEnemies = [snapshot],
            UnidentifiedNeutrals = [],
            Economy = new Economy
            {
                Minerals = 1, Vespene = 2, SupplyUsed = 3, SupplyCap = 4, WorkerCount = 5,
                MineralRate = 6, VespeneRate = 7,
            },
            FinishedUpgrades = new HashSet<int> { 15 },
            Map = new GameMap
            {
                PlayableArea = new MapRect(0, 0, 1, 1),
                Pathing = grid,
                Placement = grid,
                TerrainHeight = new Grid<float>(1, 1, [1.5f]),
                OwnStartLocation = new MapPoint(0.5, 0.5),
                EnemyStartLocations = [new MapPoint(0.5, 0.5)],
                Expansions = [],
            },
            Visibility = new Grid<CellVisibility>(1, 1, [CellVisibility.Visible]),
            Creep = grid,
        };

        var changes = UnitChanges.Between(null, state);

        CollectionAssert.AreEqual(new uint[] { 5 }, changes.Created.ToArray());
        CollectionAssert.AreEqual(new uint[] { 5 }, changes.Completed.ToArray());
        Assert.IsEmpty(changes.Died);

        var core = typeof(Grid<>).Assembly;
        Type[] types =
        [
            typeof(GameState), typeof(PlayerRace), typeof(UnitState), typeof(Vitals), typeof(UnitOrderState),
            typeof(LastSeenPlace), typeof(SnapshotState), typeof(Economy), typeof(GameMap), typeof(CellVisibility),
            typeof(UnitChanges),
        ];
        foreach (var type in types)
        {
            Assert.AreEqual(core, type.Assembly, type.Name);
        }
    }
}
