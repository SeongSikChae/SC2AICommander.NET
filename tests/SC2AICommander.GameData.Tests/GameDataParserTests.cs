using System.Text;

namespace SC2AICommander.GameData.Tests;

/// <summary>Development tests for the data rules of the game data file (not used for acceptance).</summary>
[TestClass]
public sealed class GameDataParserTests
{
    private const string Good = """
        {"game_version":"1","data_version":"A","data_build":1,"base_build":1,"data":{
          "units":[{"unit_id":0,"name":"A"},{"unit_id":1,"name":"B","race":"Terran"}],
          "abilities":[{"ability_id":0}],"upgrades":[{"upgrade_id":0,"name":"U"}],
          "buffs":[{"buff_id":0,"name":"F"}],"effects":[{"effect_id":0}]}}
        """;

    [TestMethod]
    public void ValidFileLoads()
    {
        var table = Load(Good);
        Assert.AreEqual(UnitRace.Terran, table.GetUnit(1)!.Race);
        Assert.AreEqual("A", table.FindUnit("A")!.Name);
    }

    [TestMethod]
    public void UnitIdOutOfPlaceIsRejected()
        => AssertInvalid(Good.Replace("\"unit_id\":1", "\"unit_id\":5"));

    [TestMethod]
    public void UnknownRaceIsRejected()
        => AssertInvalid(Good.Replace("\"Terran\"", "\"Terrano\""));

    [TestMethod]
    public void DuplicateUnitNameIsRejected()
        => AssertInvalid(Good.Replace("\"name\":\"B\"", "\"name\":\"A\""));

    [TestMethod]
    public void MissingDataBuildIsRejected()
        => AssertInvalid(Good.Replace("\"data_build\":1,", ""));

    [TestMethod]
    public void BrokenJsonIsRejected()
        => AssertInvalid("{");

    private static GameDataTable Load(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return GameDataTable.Load(stream);
    }

    private static void AssertInvalid(string json)
    {
        try
        {
            Load(json);
        }
        catch (InvalidDataException)
        {
            return;
        }

        Assert.Fail("InvalidDataException was expected.");
    }
}
