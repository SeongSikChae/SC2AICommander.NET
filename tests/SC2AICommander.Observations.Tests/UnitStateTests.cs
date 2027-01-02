using SC2AICommander.Core;
using SC2AICommander.Observations.Tests.TestData;
using SC2APIProtocol;

namespace SC2AICommander.Observations.Tests;

[TestClass]
public sealed class UnitStateTests
{
    private const int Marine = 48;
    private const int Scv = 45;
    private const int CommandCenter = 18;
    private const int Barracks = 21;
    private const int FlyingCommandCenter = 36;
    private const int OrbitalCommand = 132;
    private const int Mineral = 341;

    private static GameStateBuilder NewBuilder() => new(Messages.GameInfo(), Messages.Me);

    [TestMethod]
    public void MemoryFollowsTheRules()
    {
        var builder = NewBuilder();
        var enemyWithOwner4 = Messages.Enemy(208, Marine, 3.5f, 20.5f);
        enemyWithOwner4.Owner = 4;
        var first = builder.Apply(Messages.Observation(
            10,
            Messages.Own(101, Scv, 5.5f, 5.5f),
            Messages.Own(102, Marine, 6.5f, 5.5f),
            Messages.Own(103, Scv, 7.5f, 5.5f),
            Messages.Enemy(201, Marine, 10.5f, 10.5f),
            Messages.Enemy(202, Barracks, 12.5f, 12.5f),
            Messages.Enemy(203, CommandCenter, 20.5f, 20.5f),
            Messages.Enemy(204, Marine, 25.5f, 25.5f),
            Messages.Enemy(205, Marine, 26.5f, 10.5f),
            Messages.Enemy(206, Marine, 27.5f, 10.5f),
            enemyWithOwner4,
            Messages.Enemy(209, Barracks, 3.5f, 25.5f, 0.5f),
            Messages.Neutral(301, Mineral, 15, 3.5f),
            Messages.Neutral(302, Mineral, 18, 3.5f)));

        AssertTags(first.OwnUnits, 101, 102, 103);
        AssertTags(first.EnemyUnits, 201, 202, 203, 204, 205, 206, 208, 209);
        AssertTags(first.NeutralUnits, 301, 302);

        var owner0Known = Messages.Enemy(208, Marine, 3.5f, 20.5f);
        owner0Known.Owner = 0;
        var owner0New = Messages.Enemy(207, Marine, 4.5f, 20.5f);
        owner0New.Owner = 0;
        var hiddenKnown = Messages.Enemy(209, Barracks, 3.5f, 25.5f, null);
        hiddenKnown.DisplayType = DisplayType.Hidden;
        var hiddenNew = Messages.Enemy(210, Marine, 4.5f, 25.5f, null);
        hiddenNew.DisplayType = DisplayType.Hidden;

        // The places of 201 and of the enemy command center are in view, those of 204 and 302 are not.
        var second = builder.Apply(Messages.Observation(
            20,
            Messages.Enemy(102, Marine, 6.5f, 5.5f),
            Messages.Own(205, Marine, 26.5f, 10.5f),
            Messages.Enemy(206, Marine, 27.5f, 10.5f),
            owner0Known,
            owner0New,
            hiddenKnown,
            hiddenNew,
            Messages.EnemySnapshot(1002, Barracks, 12.5f, 12.5f),
            Messages.EnemySnapshot(1003, OrbitalCommand, 20.5f, 20.5f),
            Messages.NeutralSnapshot(1301, Mineral, 15, 3.5f),
            Messages.EnemySnapshot(1900, Barracks, 28.5f, 5.5f),
            Messages.NeutralSnapshot(1901, Mineral, 29, 7.5f))
            .Dead(103, 206)
            .InView((10, 10), (20, 20)));

        // The own unit that is not there stays. 102 is an enemy now and 205 is own. 103 and 206 are dead.
        AssertTags(second.OwnUnits, 101, 205);
        AssertTags(second.EnemyUnits, 102, 201, 202, 203, 204, 207, 208, 209, 210);
        AssertTags(second.NeutralUnits, 301, 302);
        AssertSnapshots(second.UnidentifiedEnemies, 1900);
        AssertSnapshots(second.UnidentifiedNeutrals, 1901);

        var enemies = second.EnemyUnits.ToDictionary(unit => unit.Tag);
        AssertPlace(enemies[201], LastSeenPlace.Empty, Marine, 10);
        AssertPlace(enemies[202], LastSeenPlace.Snapshot, Barracks, 10);
        AssertPlace(enemies[203], LastSeenPlace.Snapshot, OrbitalCommand, 10);
        AssertPlace(enemies[204], LastSeenPlace.Unchecked, Marine, 10);
        AssertPlace(second.NeutralUnits[0], LastSeenPlace.Snapshot, Mineral, 10);
        AssertPlace(second.NeutralUnits[1], LastSeenPlace.Unchecked, Mineral, 10);
        Assert.AreEqual((int)Messages.Opponent, enemies[102].Owner);
        Assert.AreEqual((int)Messages.Opponent, enemies[207].Owner);
        Assert.AreEqual(4, enemies[208].Owner);
        Assert.IsFalse(enemies[209].IsCompleted);
        Assert.AreEqual(0.5f, enemies[209].BuildProgress);
        Assert.IsTrue(enemies[210].IsCompleted);
        Assert.IsNull(enemies[210].BuildProgress);
        Assert.AreEqual((int)Messages.Me, second.OwnUnits[1].Owner);

        // The command center is shown elsewhere and its old snapshot stays. The barracks and neutral snapshots
        // are gone. A snapshot stands where the marine 201 was.
        var third = builder.Apply(Messages.Observation(
            30,
            Messages.Enemy(203, FlyingCommandCenter, 22.5f, 8.5f),
            Messages.EnemySnapshot(1003, OrbitalCommand, 20.5f, 20.5f),
            Messages.EnemySnapshot(1201, Barracks, 10.5f, 10.5f)));

        AssertTags(third.OwnUnits, 101, 205);
        AssertTags(third.EnemyUnits, 102, 201, 202, 203, 204, 207, 208, 209, 210);
        AssertTags(third.NeutralUnits, 302);
        AssertSnapshots(third.UnidentifiedEnemies, 1201);
        AssertSnapshots(third.UnidentifiedNeutrals);

        enemies = third.EnemyUnits.ToDictionary(unit => unit.Tag);
        AssertPlace(enemies[201], LastSeenPlace.Empty, Marine, 10);
        AssertPlace(enemies[202], LastSeenPlace.Empty, Barracks, 10);
        AssertPlace(enemies[203], LastSeenPlace.Unchecked, FlyingCommandCenter, 30);
        Assert.AreEqual(new MapPoint(22.5, 8.5), enemies[203].Position);

        // The dead tags of units that were only remembered drop them too.
        var fourth = builder.Apply(Messages.Observation(40).Dead(101, 204, 302));
        AssertTags(fourth.OwnUnits, 205);
        AssertTags(fourth.EnemyUnits, 102, 201, 202, 203, 207, 208, 209, 210);
        AssertTags(fourth.NeutralUnits);
    }

    [TestMethod]
    public void VisibleUnitFieldsComeFromTheObservation()
    {
        var builder = NewBuilder();
        const ulong High = 1UL << 32;

        foreach (var (loop, shift) in new (uint, float)[] { (8, 0), (16, 1) })
        {
            var own = Full(Messages.Own(High + 1, CommandCenter, 10.25f + shift, 20.75f, 0.25f + (shift / 2)), shift);
            var enemy = Full(Messages.Enemy(High + 2, Barracks, 11.125f + shift, 21.5f, 1), shift + 10);
            var neutral = Full(Messages.Neutral(High + 3, Mineral, 12 + shift, 22.5f, 1), shift + 20);

            var state = builder.Apply(Messages.Observation(loop, own, enemy, neutral));

            foreach (var (unit, line) in new[]
            {
                (state.OwnUnits.Single(), own), (state.EnemyUnits.Single(), enemy),
                (state.NeutralUnits.Single(), neutral),
            })
            {
                Assert.AreEqual((uint)line.Tag, unit.Tag);
                Assert.AreEqual(line.Tag, unit.ApiTag);
                Assert.AreEqual((int)line.UnitType, unit.Type);
                Assert.AreEqual(line.Owner, unit.Owner);
                Assert.AreEqual(line.BuildProgress >= 1, unit.IsCompleted);
                Assert.AreEqual(line.BuildProgress >= 1, unit.HasBeenCompleted);
                Assert.AreEqual(line.BuildProgress, unit.BuildProgress);
                Assert.AreEqual(new MapPoint(line.Pos.X, line.Pos.Y), unit.Position);
                Assert.AreEqual((int)loop, unit.LastSeenLoop);
                Assert.AreEqual(LastSeenPlace.Unchecked, unit.LastSeenPlace);
                Assert.AreEqual(
                    new Vitals
                    {
                        Health = line.Health, HealthMax = line.HealthMax, Shield = line.Shield,
                        ShieldMax = line.ShieldMax, Energy = line.Energy, EnergyMax = line.EnergyMax,
                    },
                    unit.Vitals);
            }

            var mine = state.OwnUnits.Single();
            CollectionAssert.AreEqual(
                own.Orders.Select(order => new UnitOrderState
                {
                    AbilityId = (int)order.AbilityId, Progress = order.Progress,
                }).ToArray(),
                mine.Orders!.ToArray());
            Assert.AreEqual(own.IsPowered, mine.IsPowered);
            Assert.AreEqual((uint)own.AddOnTag, mine.AddOnTag);
            Assert.AreEqual(own.AssignedHarvesters, mine.AssignedHarvesters);
            Assert.AreEqual(own.IdealHarvesters, mine.IdealHarvesters);

            foreach (var other in new[] { state.EnemyUnits.Single(), state.NeutralUnits.Single() })
            {
                Assert.IsNull(other.Orders);
                Assert.IsNull(other.IsPowered);
                Assert.IsNull(other.AddOnTag);
                Assert.IsNull(other.AssignedHarvesters);
                Assert.IsNull(other.IdealHarvesters);
            }
        }

        var bare = NewBuilder().Apply(Messages.Observation(
            8,
            Messages.Own(1, CommandCenter, 10.5f, 20.5f, null),
            Messages.Enemy(2, Barracks, 11.5f, 21.5f, null)));
        var ownBare = bare.OwnUnits.Single();
        Assert.IsNull(ownBare.BuildProgress);
        Assert.IsNull(ownBare.Vitals);
        Assert.IsEmpty(ownBare.Orders!);
        Assert.IsFalse(ownBare.IsPowered);
        Assert.IsNull(ownBare.AddOnTag);
        Assert.AreEqual(0, ownBare.AssignedHarvesters);
        Assert.AreEqual(0, ownBare.IdealHarvesters);
        Assert.IsNull(bare.EnemyUnits.Single().BuildProgress);
        Assert.IsNull(bare.EnemyUnits.Single().Vitals);

        // Health alone leaves the other values of the vitals at zero.
        var healthOnly = NewBuilder().Apply(Messages.Observation(
            8, Messages.Own(1, Marine, 1.5f, 1.5f).WithHealth(40, 45)));
        Assert.AreEqual(
            new Vitals { Health = 40, HealthMax = 45, Shield = 0, ShieldMax = 0, Energy = 0, EnergyMax = 0 },
            healthOnly.OwnUnits.Single().Vitals);
    }

    [TestMethod]
    public void MissingOwnUnitKeepsProgressOnly()
    {
        var builder = NewBuilder();
        var building = Full(Messages.Own(1, Barracks, 5.5f, 5.5f, 0.5f), 0);
        var done = Full(Messages.Own(2, CommandCenter, 15.5f, 5.5f, 1), 1);
        builder.Apply(Messages.Observation(8, building, done));

        var missing = builder.Apply(Messages.Observation(16));

        AssertTags(missing.OwnUnits, 1, 2);
        foreach (var (unit, progress) in missing.OwnUnits.Zip(new[] { 0.5f, 1f }))
        {
            Assert.AreEqual(progress, unit.BuildProgress);
            Assert.AreEqual(progress >= 1, unit.IsCompleted);
            Assert.AreEqual(8, unit.LastSeenLoop);
            Assert.AreEqual((ulong)unit.Tag, unit.ApiTag);
            Assert.IsNull(unit.Position);
            Assert.IsNull(unit.Vitals);
            Assert.IsNull(unit.Orders);
            Assert.IsNull(unit.IsPowered);
            Assert.IsNull(unit.AddOnTag);
            Assert.IsNull(unit.AssignedHarvesters);
            Assert.IsNull(unit.IdealHarvesters);
        }

        var back = builder.Apply(Messages.Observation(
            24,
            Full(Messages.Own(1, Barracks, 6.5f, 5.5f, 0.75f), 2),
            Full(Messages.Own(2, OrbitalCommand, 16.5f, 5.5f, 1), 3)));

        var first = back.OwnUnits[0];
        Assert.AreEqual(0.75f, first.BuildProgress);
        Assert.AreEqual(24, first.LastSeenLoop);
        Assert.AreEqual(new MapPoint(6.5, 5.5), first.Position);
        Assert.AreEqual(102f, first.Vitals!.Health);
        Assert.HasCount(2, first.Orders!);
        Assert.AreEqual(OrbitalCommand, back.OwnUnits[1].Type);
    }

    [TestMethod]
    public void HiddenEnemyKeepsProgressAndDropsVitals()
    {
        var builder = NewBuilder();
        Unit HiddenOnly()
        {
            var unit = Messages.Enemy(2, Marine, 4.5f, 4.5f, null);
            unit.DisplayType = DisplayType.Hidden;
            return unit;
        }

        var seen = builder.Apply(Messages.Observation(
            10,
            Messages.Enemy(1, Barracks, 10.5f, 10.5f, 0.5f).WithHealth(300, 1000),
            HiddenOnly(),
            Messages.Enemy(3, Marine, 6.5f, 4.5f).WithHealth(45, 45),
            Messages.Neutral(4, Mineral, 15, 3.5f).WithHealth(5, 5)));
        Assert.AreEqual(300f, seen.EnemyUnits[0].Vitals!.Health);

        var hidden = Messages.Enemy(3, Marine, 6.5f, 4.5f, null);
        hidden.DisplayType = DisplayType.Hidden;
        var gone = builder.Apply(Messages.Observation(20, HiddenOnly(), hidden));
        Assert.AreEqual(0.5f, gone.EnemyUnits[0].BuildProgress);
        Assert.IsNull(gone.EnemyUnits[0].Vitals);
        Assert.IsNull(gone.EnemyUnits[1].BuildProgress);
        Assert.IsNull(gone.EnemyUnits[2].Vitals);
        Assert.IsNull(gone.NeutralUnits.Single().Vitals);

        var snapshot = builder.Apply(Messages.Observation(
            30, Messages.EnemySnapshot(1001, Barracks, 10.5f, 10.5f, 0.7f).WithHealth(700, 1000), HiddenOnly()));
        Assert.AreEqual(0.7f, snapshot.EnemyUnits[0].BuildProgress);
        Assert.AreEqual(LastSeenPlace.Snapshot, snapshot.EnemyUnits[0].LastSeenPlace);
        Assert.IsNull(snapshot.EnemyUnits[0].Vitals);

        var empty = builder.Apply(Messages.Observation(40, HiddenOnly()));
        Assert.AreEqual(0.7f, empty.EnemyUnits[0].BuildProgress);
        Assert.IsFalse(empty.EnemyUnits[0].IsCompleted);
        Assert.IsNull(empty.EnemyUnits[0].Vitals);
        Assert.IsNull(empty.EnemyUnits[1].BuildProgress);

        var again = builder.Apply(Messages.Observation(
            50, Messages.Enemy(1, Barracks, 10.5f, 10.5f, 0.75f).WithHealth(800, 1000)));
        Assert.AreEqual(0.75f, again.EnemyUnits[0].BuildProgress);
        Assert.AreEqual(800f, again.EnemyUnits[0].Vitals!.Health);
    }

    [TestMethod]
    public void HasBeenCompletedRemembersCompletion()
    {
        var builder = NewBuilder();
        var first = builder.Apply(Messages.Observation(
            8, Messages.Own(1, Barracks, 5.5f, 5.5f, 1), Messages.Own(2, Barracks, 15.5f, 5.5f, 0.2f)));
        var second = builder.Apply(Messages.Observation(16, Messages.Own(1, Barracks, 5.5f, 5.5f, 0.3f)));
        var third = builder.Apply(Messages.Observation(
            24, Messages.Own(1, Barracks, 5.5f, 5.5f, 0.3f), Messages.Own(2, Barracks, 15.5f, 5.5f, 0.6f)));

        Assert.IsTrue(first.OwnUnits[0].HasBeenCompleted);
        foreach (var state in new[] { second, third })
        {
            Assert.IsFalse(state.OwnUnits[0].IsCompleted);
            Assert.IsTrue(state.OwnUnits[0].HasBeenCompleted);
        }

        foreach (var state in new[] { first, second, third })
        {
            Assert.IsFalse(state.OwnUnits[1].IsCompleted);
            Assert.IsFalse(state.OwnUnits[1].HasBeenCompleted);
        }
    }

    [TestMethod]
    public void OrdersAreKeptInOrder()
    {
        var barracks = Messages.Own(1, Barracks, 5.5f, 5.5f);
        barracks.Orders.Add([Messages.Order(560, 0.4f), Messages.Order(560)]);
        var scv = Messages.Own(2, Scv, 8.5f, 5.5f);
        scv.Orders.Add([Messages.Order(295), Messages.Order(16), Messages.Order(23, 0.25f)]);

        var state = NewBuilder().Apply(Messages.Observation(8, barracks, scv, Messages.Own(3, Scv, 9.5f, 5.5f)));

        CollectionAssert.AreEqual(
            new[] { (560, 0.4f), (560, 0f) }, Orders(state.OwnUnits[0]));
        CollectionAssert.AreEqual(
            new[] { (295, 0f), (16, 0f), (23, 0.25f) }, Orders(state.OwnUnits[1]));
        Assert.IsEmpty(state.OwnUnits[2].Orders!);

        static (int, float)[] Orders(UnitState unit) =>
            [.. unit.Orders!.Select(order => (order.AbilityId, order.Progress))];
    }

    // Gives every other column of a line a value of its own.
    private static Unit Full(Unit unit, float shift)
    {
        unit.Health = 100 + shift;
        unit.HealthMax = 1500 + shift;
        unit.Shield = 200 + shift;
        unit.ShieldMax = 300 + shift;
        unit.Energy = 3.5f + shift;
        unit.EnergyMax = 400 + shift;
        unit.Orders.Add([Messages.Order(524 + (uint)shift, 0.5f), Messages.Order(1853)]);
        unit.IsPowered = shift % 2 == 0;
        unit.AddOnTag = (1UL << 32) + 9 + (ulong)shift;
        unit.AssignedHarvesters = 8 + (int)shift;
        unit.IdealHarvesters = 16 + (int)shift;
        return unit;
    }

    private static void AssertTags(IEnumerable<UnitState> units, params uint[] tags) =>
        CollectionAssert.AreEqual(tags, units.Select(unit => unit.Tag).ToArray());

    private static void AssertSnapshots(IEnumerable<SnapshotState> snapshots, params ulong[] tags) =>
        CollectionAssert.AreEqual(tags, snapshots.Select(snapshot => snapshot.ApiTag).ToArray());

    private static void AssertPlace(UnitState unit, LastSeenPlace place, int type, int loop)
    {
        Assert.AreEqual(place, unit.LastSeenPlace, $"unit {unit.Tag}");
        Assert.AreEqual(type, unit.Type, $"unit {unit.Tag}");
        Assert.AreEqual(loop, unit.LastSeenLoop, $"unit {unit.Tag}");
    }
}
