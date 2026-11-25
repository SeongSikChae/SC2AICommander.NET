using System.Text;
using SC2AICommander.Replay;

namespace SC2AICommander.GameData.Tests.TestData;

/// <summary>Collects unit and upgrade names from the tracker events of the real replay.</summary>
internal static class TrackerNames
{
    private static readonly string[] UnitEvents =
    [
        "NNet.Replay.Tracker.SUnitBornEvent",
        "NNet.Replay.Tracker.SUnitInitEvent",
        "NNet.Replay.Tracker.SUnitTypeChangeEvent",
    ];

    private const string UpgradeEvent = "NNet.Replay.Tracker.SUpgradeEvent";

    public static IReadOnlySet<string> Units { get; } = Collect(UnitEvents, "UnitTypeName");

    public static IReadOnlySet<string> Upgrades { get; } = Collect([UpgradeEvent], "UpgradeTypeName");

    private static HashSet<string> Collect(string[] eventNames, string property)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "replay-97563.SC2Replay");
        using var reader = ReplayReader.Open(path);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in reader.ReadTrackerEvents())
        {
            if (!eventNames.Contains(e.Name) || e.Body is null)
            {
                continue;
            }

            var prop = e.Body.GetType().GetProperty(property)
                ?? throw new InvalidOperationException($"{e.Name} has no {property}.");
            var bytes = (byte[])prop.GetValue(e.Body)!;
            names.Add(Encoding.UTF8.GetString(bytes));
        }

        return names;
    }
}
