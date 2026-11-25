using System.Text.Json;

namespace SC2AICommander.GameData.Tests.TestData;

/// <summary>Reads the copied game data file independently of the implementation, for expected values.</summary>
internal static class RawGameData
{
    private static readonly JsonDocument Document = JsonDocument.Parse(File.ReadAllBytes(
        Path.Combine(AppContext.BaseDirectory, "TestData", "game-data-97563.json")));

    public static string TopString(string name) => Document.RootElement.GetProperty(name).GetString()!;

    public static int TopInt(string name) => Document.RootElement.GetProperty(name).GetInt32();

    public static IReadOnlyList<JsonElement> Units { get; } = List("units");

    public static IReadOnlyList<JsonElement> Abilities { get; } = List("abilities");

    public static IReadOnlyList<JsonElement> Upgrades { get; } = List("upgrades");

    public static IReadOnlyList<JsonElement> Buffs { get; } = List("buffs");

    public static IReadOnlyList<JsonElement> Effects { get; } = List("effects");

    public static int? Int(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) ? v.GetInt32() : null;

    public static double? Double(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) ? v.GetDouble() : null;

    public static bool? Bool(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) ? v.GetBoolean() : null;

    public static string? String(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) ? v.GetString() : null;

    public static int[]? IntArray(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) ? v.EnumerateArray().Select(x => x.GetInt32()).ToArray() : null;

    private static IReadOnlyList<JsonElement> List(string name)
        => Document.RootElement.GetProperty("data").GetProperty(name).EnumerateArray().ToList();
}
