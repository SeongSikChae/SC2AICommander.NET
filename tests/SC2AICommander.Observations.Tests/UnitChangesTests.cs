using SC2AICommander.Core;
using SC2AICommander.Observations.Tests.TestData;

namespace SC2AICommander.Observations.Tests;

[TestClass]
public sealed class UnitChangesTests
{
    private const int Marine = 48;
    private const int Barracks = 21;
    private const int Mineral = 341;

    [TestMethod]
    public void ChangesCoverAllUnitLists()
    {
        var builder = new GameStateBuilder(Messages.GameInfo(), Messages.Me);
        var earlier = builder.Apply(Messages.Observation(
            8,
            Messages.Own(5, Marine, 5.5f, 5.5f),
            Messages.Own(7, Barracks, 9.5f, 9.5f, 0.5f),
            Messages.Enemy(2, Marine, 20.5f, 20.5f)));
        var later = builder.Apply(Messages.Observation(
            16,
            Messages.Own(7, Barracks, 9.5f, 9.5f, 1),
            Messages.Own(9, Marine, 10.5f, 10.5f),
            Messages.Enemy(4, Barracks, 22.5f, 22.5f, 0.25f),
            Messages.Neutral(3, Mineral, 15, 3.5f),
            Messages.EnemySnapshot(1001, Barracks, 25.5f, 5.5f))
            .Dead(2));

        var changes = UnitChanges.Between(earlier, later);

        CollectionAssert.AreEqual(new uint[] { 3, 4, 9 }, changes.Created.ToArray());
        CollectionAssert.AreEqual(new uint[] { 2 }, changes.Died.ToArray());
        CollectionAssert.AreEqual(new uint[] { 3, 7, 9 }, changes.Completed.ToArray());
        Assert.HasCount(1, later.UnidentifiedEnemies);

        var fromNothing = UnitChanges.Between(null, later);

        CollectionAssert.AreEqual(new uint[] { 3, 4, 5, 7, 9 }, fromNothing.Created.ToArray());
        CollectionAssert.AreEqual(new uint[] { 3, 5, 7, 9 }, fromNothing.Completed.ToArray());
        Assert.IsEmpty(fromNothing.Died);
        Assert.ThrowsExactly<ArgumentNullException>(() => UnitChanges.Between(earlier, null!));
    }
}
