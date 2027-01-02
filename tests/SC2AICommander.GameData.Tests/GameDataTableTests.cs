using SC2AICommander.GameData.Tests.TestData;

namespace SC2AICommander.GameData.Tests;

[TestClass]
public sealed class GameDataTableTests
{
    private static readonly GameDataTable Table = GameDataTable.Default;

    [TestMethod]
    public void CountsAndIdsAreContiguous()
    {
        Assert.HasCount(2010, Table.Units);
        Assert.HasCount(4137, Table.Abilities);
        Assert.HasCount(306, Table.Upgrades);
        Assert.HasCount(308, Table.Buffs);
        Assert.HasCount(13, Table.Effects);

        for (var i = 0; i < Table.Units.Count; i++) Assert.AreEqual(i, Table.GetUnit(i)!.Id);
        for (var i = 0; i < Table.Abilities.Count; i++) Assert.AreEqual(i, Table.GetAbility(i)!.Id);
        for (var i = 0; i < Table.Upgrades.Count; i++) Assert.AreEqual(i, Table.GetUpgrade(i)!.Id);
        for (var i = 0; i < Table.Buffs.Count; i++) Assert.AreEqual(i, Table.GetBuff(i)!.Id);
        for (var i = 0; i < Table.Effects.Count; i++) Assert.AreEqual(i, Table.GetEffect(i)!.Id);
    }

    [TestMethod]
    public void IdentityFieldsMatchFile()
    {
        for (var i = 0; i < RawGameData.Units.Count; i++)
        {
            var raw = RawGameData.Units[i];
            var u = Table.GetUnit(i)!;
            Assert.AreEqual(RawGameData.String(raw, "name") ?? "", u.Name, $"unit {i}");
            Assert.AreEqual(RawGameData.Bool(raw, "available") ?? false, u.Available, $"unit {i}");
        }

        for (var i = 0; i < RawGameData.Abilities.Count; i++)
        {
            var raw = RawGameData.Abilities[i];
            var a = Table.GetAbility(i)!;
            Assert.AreEqual(RawGameData.String(raw, "link_name") ?? "", a.LinkName, $"ability {i}");
            Assert.AreEqual(RawGameData.Int(raw, "link_index") ?? 0, a.LinkIndex, $"ability {i}");
            Assert.AreEqual(RawGameData.String(raw, "button_name") ?? "", a.ButtonName, $"ability {i}");
            Assert.AreEqual(RawGameData.String(raw, "friendly_name") ?? "", a.FriendlyName, $"ability {i}");
            Assert.AreEqual(NullIfZero(RawGameData.Int(raw, "remaps_to_ability_id")), a.RemapsToAbilityId, $"ability {i}");
            Assert.AreEqual(RawGameData.Bool(raw, "available") ?? false, a.Available, $"ability {i}");
        }

        for (var i = 0; i < RawGameData.Upgrades.Count; i++)
        {
            Assert.AreEqual(RawGameData.String(RawGameData.Upgrades[i], "name") ?? "", Table.GetUpgrade(i)!.Name, $"upgrade {i}");
        }

        for (var i = 0; i < RawGameData.Buffs.Count; i++)
        {
            Assert.AreEqual(RawGameData.String(RawGameData.Buffs[i], "name") ?? "", Table.GetBuff(i)!.Name, $"buff {i}");
        }

        for (var i = 0; i < RawGameData.Effects.Count; i++)
        {
            var raw = RawGameData.Effects[i];
            var e = Table.GetEffect(i)!;
            Assert.AreEqual(RawGameData.String(raw, "name") ?? "", e.Name, $"effect {i}");
            Assert.AreEqual(RawGameData.String(raw, "friendly_name") ?? "", e.FriendlyName, $"effect {i}");
            Assert.AreEqual(RawGameData.Double(raw, "radius") ?? 0.0, e.Radius, $"effect {i}");
        }

        Assert.AreEqual("Marine", Table.GetUnit(48)!.Name);
        Assert.AreEqual("BarracksTrain", Table.GetAbility(560)!.LinkName);
        Assert.AreEqual("Marine", Table.GetAbility(560)!.ButtonName);
        Assert.AreEqual("attack", Table.GetAbility(23)!.LinkName);
        Assert.AreEqual(3674, Table.GetAbility(23)!.RemapsToAbilityId);
        Assert.AreEqual(string.Empty, Table.GetAbility(1)!.LinkName);
        Assert.AreEqual("Stimpack", Table.GetUpgrade(15)!.Name);
        Assert.AreEqual("Stimpack", Table.GetBuff(27)!.Name);
        Assert.AreEqual("PsiStormPersistent", Table.GetEffect(1)!.Name);
        Assert.AreEqual("PsiStorm", Table.GetEffect(1)!.FriendlyName);
        Assert.AreEqual(1.5, Table.GetEffect(1)!.Radius);
    }

    [TestMethod]
    public void VersionMatchesFile()
    {
        Assert.AreEqual(RawGameData.TopString("game_version"), Table.GameVersion);
        Assert.AreEqual(RawGameData.TopString("data_version"), Table.DataVersion);
        Assert.AreEqual("5.0.16.97563", Table.GameVersion);
        Assert.AreEqual("F364D7C8BB1A0444ABC9BEE547B3FBB3", Table.DataVersion);
        Assert.AreEqual(97563, Table.DataBuild);
        Assert.AreEqual(97563, Table.BaseBuild);
    }

    [TestMethod]
    public void AllNamedBuffsAreFound()
    {
        var named = 0;
        for (var i = 0; i < RawGameData.Buffs.Count; i++)
        {
            var name = RawGameData.String(RawGameData.Buffs[i], "name");
            if (string.IsNullOrEmpty(name))
            {
                continue;
            }

            named++;
            var found = Table.FindBuff(name);
            Assert.IsNotNull(found, name);
            Assert.AreEqual(i, found.Id, name);
        }

        Assert.AreEqual(185, named);
        Assert.AreEqual(27, Table.FindBuff("Stimpack")!.Id);
        Assert.AreEqual(11, Table.FindBuff("QueenSpawnLarvaTimer")!.Id);
    }

    [TestMethod]
    public void UnknownIdsAndNamesReturnNull()
    {
        Assert.IsNull(Table.GetUnit(-1));
        Assert.IsNull(Table.GetUnit(2010));
        Assert.IsNull(Table.GetAbility(-1));
        Assert.IsNull(Table.GetAbility(4137));
        Assert.IsNull(Table.GetUpgrade(-1));
        Assert.IsNull(Table.GetUpgrade(306));
        Assert.IsNull(Table.GetBuff(-1));
        Assert.IsNull(Table.GetBuff(308));
        Assert.IsNull(Table.GetEffect(-1));
        Assert.IsNull(Table.GetEffect(13));

        Assert.IsNull(Table.FindUnit("Marin"));
        Assert.IsNull(Table.FindUnit("marine"));
        Assert.IsNull(Table.FindUnit(""));
        Assert.IsNull(Table.FindUpgrade("SprayTerran"));
        Assert.IsNull(Table.FindUpgrade("stimpack"));
        Assert.IsNull(Table.FindUpgrade(""));
        Assert.IsNull(Table.FindBuff("stimpack"));
        Assert.IsNull(Table.FindBuff(""));
        Assert.IsNull(Table.FindBuff("NoSuchBuff"));
    }

    [TestMethod]
    public void ResourceFlagsMatchFile()
    {
        Assert.HasCount(Table.Units.Count, RawGameData.Units);
        for (var i = 0; i < RawGameData.Units.Count; i++)
        {
            var raw = RawGameData.Units[i];
            var unit = Table.GetUnit(i)!;
            Assert.AreEqual(RawGameData.Bool(raw, "has_minerals") ?? false, unit.HasMinerals, $"unit {i}");
            Assert.AreEqual(RawGameData.Bool(raw, "has_vespene") ?? false, unit.HasVespene, $"unit {i}");
        }

        Assert.IsTrue(Table.Units.Any(unit => unit.HasMinerals));
        Assert.IsTrue(Table.Units.Any(unit => unit.HasVespene));
    }

    [TestMethod]
    public void NullNamesThrow()
    {
        Assert.AreEqual(typeof(ArgumentNullException), Throws(() => Table.FindUnit(null!)));
        Assert.AreEqual(typeof(ArgumentNullException), Throws(() => Table.FindUpgrade(null!)));
        Assert.AreEqual(typeof(ArgumentNullException), Throws(() => Table.FindBuff(null!)));
    }

    private static Type? Throws(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception ex)
        {
            return ex.GetType();
        }
    }

    private static int? NullIfZero(int? v) => v == 0 ? null : v;
}
