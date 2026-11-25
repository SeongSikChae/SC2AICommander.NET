using Biz.Bizadm.MPQ.NET;

namespace SC2AICommander.Replay.Tests.TestData;

/// <summary>Access to the real build 97563 replay and a helper that rebuilds it with changed parts.</summary>
internal static class RealReplay
{
    public const string HeaderName = "header";
    public const string Details = "replay.details";
    public const string InitData = "replay.initData";
    public const string GameEvents = "replay.game.events";
    public const string TrackerEvents = "replay.tracker.events";
    public const string MessageEvents = "replay.message.events";
    public const string AttributeEvents = "replay.attributes.events";

    private static readonly string[] InnerFiles =
        [Details, InitData, GameEvents, TrackerEvents, MessageEvents, AttributeEvents];

    public static string Path { get; } =
        System.IO.Path.Combine(AppContext.BaseDirectory, "TestData", "replay-97563.SC2Replay");

    /// <summary>
    /// Reads the user data block (name <see cref="HeaderName"/>) and the inner files of the real replay,
    /// lets <paramref name="change"/> replace each (null result removes it), and packs a new replay.
    /// Empty source files are passed as empty arrays and are not written when left empty.
    /// </summary>
    public static byte[] Rebuild(Func<string, byte[]?, byte[]?> change)
    {
        var raw = File.ReadAllBytes(Path);
        var userDataLength = BitConverter.ToInt32(raw, 12);
        var mpqOffset = BitConverter.ToInt32(raw, 8);
        var header = raw.AsSpan(16, userDataLength).ToArray();

        var files = new List<(string Name, byte[] Data)>();
        using (var source = MpqArchive.Open(new MemoryStream(raw, mpqOffset, raw.Length - mpqOffset), MpqOpenMode.Read, false, new MpqOpenOptions()))
        {
            foreach (var name in InnerFiles)
            {
                byte[]? data = null;
                if (source.Contains(name))
                {
                    using var stream = source.OpenFile(name);
                    using var buffer = new MemoryStream();
                    stream.CopyTo(buffer);
                    data = buffer.ToArray();
                }

                var changed = change(name, data);
                if (changed is { Length: > 0 })
                {
                    files.Add((name, changed));
                }
            }
        }

        var newHeader = change(HeaderName, header) ?? header;
        return SyntheticReplay.Pack(newHeader, files);
    }
}
