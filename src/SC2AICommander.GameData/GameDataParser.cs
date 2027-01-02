using System.Text.Json;

namespace SC2AICommander.GameData;

/// <summary>Reads the game data JSON file into definition lists.</summary>
internal static class GameDataParser
{
    internal sealed record Parsed(
        string GameVersion, string DataVersion, int DataBuild, int BaseBuild,
        UnitTypeData[] Units, AbilityData[] Abilities, UpgradeData[] Upgrades, BuffData[] Buffs, EffectData[] Effects);

    public static Parsed Parse(Stream stream)
    {
        try
        {
            using var doc = JsonDocument.Parse(stream);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Invalid("The root is not an object.");
            }

            var gameVersion = RequiredString(root, "game_version");
            var dataVersion = RequiredString(root, "data_version");
            var dataBuild = RequiredInt(root, "data_build");
            var baseBuild = RequiredInt(root, "base_build");
            if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
            {
                throw Invalid("'data' is missing or not an object.");
            }

            var units = ReadList(data, "units", "unit_id", ReadUnit);
            var abilities = ReadList(data, "abilities", "ability_id", ReadAbility);
            var upgrades = ReadList(data, "upgrades", "upgrade_id", ReadUpgrade);
            var buffs = ReadList(data, "buffs", "buff_id", ReadBuff);
            var effects = ReadList(data, "effects", "effect_id", ReadEffect);
            return new Parsed(gameVersion, dataVersion, dataBuild, baseBuild, units, abilities, upgrades, buffs, effects);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("The game data file is not valid JSON.", ex);
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidDataException("The game data file has a field of an unexpected type.", ex);
        }
        catch (FormatException ex)
        {
            throw new InvalidDataException("The game data file has a field of an unexpected type.", ex);
        }
    }

    private static InvalidDataException Invalid(string message) => new("Invalid game data file: " + message);

    private static string RequiredString(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.String)
        {
            throw Invalid($"'{name}' is missing or not a string.");
        }

        return v.GetString()!;
    }

    private static int RequiredInt(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt32(out var i))
        {
            throw Invalid($"'{name}' is missing or not an integer.");
        }

        return i;
    }

    private static T[] ReadList<T>(JsonElement data, string listName, string idName, Func<JsonElement, T> read)
        where T : class
    {
        if (!data.TryGetProperty(listName, out var arr) || arr.ValueKind != JsonValueKind.Array)
        {
            throw Invalid($"'{listName}' is missing or not an array.");
        }

        var result = new T[arr.GetArrayLength()];
        var i = 0;
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                throw Invalid($"'{listName}' item {i} is not an object.");
            }

            if (Int(item, idName) != i)
            {
                throw Invalid($"'{listName}' item {i} has a different '{idName}'.");
            }

            result[i] = read(item);
            i++;
        }

        return result;
    }

    private static int Int(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) ? v.GetInt32() : 0;

    private static double Dbl(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) ? v.GetDouble() : 0.0;

    private static bool Bool(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.GetBoolean();

    private static string Str(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) ? v.GetString() ?? string.Empty : string.Empty;

    private static int? OptInt(JsonElement e, string name)
    {
        var i = Int(e, name);
        return i == 0 ? null : i;
    }

    private static UnitRace Race(JsonElement e)
    {
        var s = Str(e, "race");
        return s switch
        {
            "" or "NoRace" => UnitRace.None,
            "Terran" => UnitRace.Terran,
            "Zerg" => UnitRace.Zerg,
            "Protoss" => UnitRace.Protoss,
            "Random" => UnitRace.Random,
            _ => throw Invalid($"Unknown race '{s}'."),
        };
    }

    private static UnitTypeData ReadUnit(JsonElement e)
    {
        var aliases = new List<int>();
        if (e.TryGetProperty("tech_alias", out var arr))
        {
            foreach (var a in arr.EnumerateArray())
            {
                aliases.Add(a.GetInt32());
            }
        }

        return new UnitTypeData(
            Int(e, "unit_id"), Str(e, "name"), Bool(e, "available"), Race(e),
            Int(e, "mineral_cost"), Int(e, "vespene_cost"),
            Dbl(e, "food_required"), Dbl(e, "food_provided"), Dbl(e, "build_time"),
            OptInt(e, "ability_id"), OptInt(e, "tech_requirement"), Bool(e, "require_attached"),
            aliases.ToArray(), OptInt(e, "unit_alias"), Bool(e, "has_minerals"), Bool(e, "has_vespene"));
    }

    private static AbilityData ReadAbility(JsonElement e) => new(
        Int(e, "ability_id"), Str(e, "link_name"), Int(e, "link_index"), Str(e, "button_name"),
        Str(e, "friendly_name"), OptInt(e, "remaps_to_ability_id"), Bool(e, "available"));

    private static UpgradeData ReadUpgrade(JsonElement e) => new(
        Int(e, "upgrade_id"), Str(e, "name"), Int(e, "mineral_cost"), Int(e, "vespene_cost"),
        Dbl(e, "research_time"), OptInt(e, "ability_id"));

    private static BuffData ReadBuff(JsonElement e) => new(Int(e, "buff_id"), Str(e, "name"));

    private static EffectData ReadEffect(JsonElement e) => new(
        Int(e, "effect_id"), Str(e, "name"), Str(e, "friendly_name"), Dbl(e, "radius"));
}
