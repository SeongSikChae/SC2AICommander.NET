using System.Reflection;
using System.Text;
using Biz.Bizadm.MPQ.NET;
using Biz.Bizadm.S2Protocol.NET.Common.Game;
using Biz.Bizadm.S2Protocol.NET.Common.Replay;
using Biz.Bizadm.S2Protocol.NET.Protocols;

namespace SC2AICommander.Replay.Tests.TestData;

/// <summary>A details player for <see cref="SyntheticReplay.SetPlayers"/>.</summary>
internal sealed record SyntheticPlayer(
    string Name,
    string Race,
    int Control,
    int TeamId,
    int Result,
    int? WorkingSetSlotId = null);

/// <summary>A lobby slot for <see cref="SyntheticReplay.SetLobby"/>.</summary>
internal sealed record SyntheticSlot(int Control, int? UserId, int Observe, int? WorkingSetSlotId = null);

/// <summary>Builds replay bytes for any protocol build with the package encoders.</summary>
internal static class SyntheticReplay
{
    private static readonly System.Reflection.Assembly PackageAssembly = typeof(S2ProtocolRegistry).Assembly;

    /// <summary>
    /// Builds a replay whose header says <paramref name="headerBaseBuild"/> and whose details and initdata are
    /// encoded with the <paramref name="protocolBuild"/> types. No event files are written.
    /// </summary>
    public static byte[] Build(
        int protocolBuild,
        int headerBaseBuild,
        Action<object> details,
        Action<object> initData,
        long gameLoops = 1234)
    {
        var protocol = S2ProtocolRegistry.Get(protocolBuild, new ProtocolResolveOptions());
        var ns = $"Biz.Bizadm.S2Protocol.NET.Versions.Protocol{protocolBuild}";

        // The package decodes the header with the latest protocol, so encode it with the latest too.
        var latest = S2ProtocolRegistry.Latest;
        var header = Fill(PackageAssembly.GetType($"Biz.Bizadm.S2Protocol.NET.Versions.Protocol{latest.BaseBuild}.Replay.SHeader")!);
        Set(header, "Signature", Encoding.ASCII.GetBytes("StarCraft II replay\u001b11"));
        Set(header, "Version.BaseBuild", headerBaseBuild);
        Set(header, "Version.Build", headerBaseBuild);
        Set(header, "Version.Major", 2);
        Set(header, "ElapsedGameLoops", gameLoops);

        var detailsObject = Fill(PackageAssembly.GetType($"{ns}.Game.SDetails")!);
        details(detailsObject);
        var initObject = Fill(PackageAssembly.GetType($"{ns}.Replay.SInitData")!);
        initData(initObject);

        var headerBytes = latest.EncodeHeader((IHeader)header);
        var detailsBytes = protocol.EncodeDetails((IDetails)detailsObject);
        var initBytes = protocol.EncodeInitData((IInitData)initObject);

        return Pack(headerBytes, [("replay.details", detailsBytes), ("replay.initData", initBytes)]);
    }

    /// <summary>Packs a user data header block and inner files into replay bytes.</summary>
    public static byte[] Pack(byte[] headerBytes, IReadOnlyList<(string Name, byte[] Data)> files)
    {
        var archive = new MemoryStream();
        using (var mpq = MpqArchive.Create(archive, MpqArchiveCreateOptions.Default, true))
        {
            foreach (var (name, data) in files)
            {
                mpq.AddFile(name, new MemoryStream(data), new MpqAddFileOptions());
            }

            mpq.Flush();
        }

        var mpqBytes = archive.ToArray();
        const int mpqOffset = 1024;
        var result = new byte[mpqOffset + mpqBytes.Length];
        "MPQ\u001b"u8.CopyTo(result);
        BitConverter.GetBytes(512).CopyTo(result, 4);
        BitConverter.GetBytes(mpqOffset).CopyTo(result, 8);
        BitConverter.GetBytes(headerBytes.Length).CopyTo(result, 12);
        headerBytes.CopyTo(result, 16);
        mpqBytes.CopyTo(result, mpqOffset);
        return result;
    }

    /// <summary>Sets title, map file name, speed and players on a details object.</summary>
    public static void SetPlayers(object details, params SyntheticPlayer[] players)
    {
        var elementType = details.GetType().GetProperty("PlayerList")!.PropertyType.GetElementType()!;
        var array = Array.CreateInstance(elementType, players.Length);
        for (var i = 0; i < players.Length; i++)
        {
            var p = players[i];
            var item = Fill(elementType);
            Set(item, "Name", Encoding.UTF8.GetBytes(p.Name));
            Set(item, "Race", Encoding.UTF8.GetBytes(p.Race));
            Set(item, "Control", p.Control);
            Set(item, "TeamId", p.TeamId);
            Set(item, "Result", p.Result);
            Set(item, "Observe", 0);
            Set(item, "WorkingSetSlotId", p.WorkingSetSlotId);
            array.SetValue(item, i);
        }

        Set(details, "PlayerList", array);
    }

    /// <summary>Replaces the details cache handles with <paramref name="handles"/> (any byte lengths).</summary>
    public static void SetCacheHandles(object details, params byte[][] handles) => Set(details, "CacheHandles", handles);

    /// <summary>Sets lobby slots and the rating of each user (index = user id; null = no rating).</summary>
    public static void SetLobby(object initData, IReadOnlyList<SyntheticSlot> slots, IReadOnlyList<int?> ratings)
    {
        var lobby = Get(initData, "SyncLobbyState.LobbyState");
        var slotType = lobby.GetType().GetProperty("Slots")!.PropertyType.GetElementType()!;
        var slotArray = Array.CreateInstance(slotType, slots.Count);
        for (var i = 0; i < slots.Count; i++)
        {
            var s = slots[i];
            var item = Fill(slotType);
            Set(item, "Control", s.Control);
            Set(item, "UserId", s.UserId);
            Set(item, "Observe", s.Observe);
            Set(item, "WorkingSetSlotId", s.WorkingSetSlotId);
            slotArray.SetValue(item, i);
        }

        Set(lobby, "Slots", slotArray);

        var sync = Get(initData, "SyncLobbyState");
        var userType = sync.GetType().GetProperty("UserInitialData")!.PropertyType.GetElementType()!;
        var userArray = Array.CreateInstance(userType, ratings.Count);
        for (var i = 0; i < ratings.Count; i++)
        {
            var item = Fill(userType);
            Set(item, "ClanLogo", null);
            Set(item, "ScaledRating", ratings[i]);
            userArray.SetValue(item, i);
        }

        Set(sync, "UserInitialData", userArray);
    }

    /// <summary>Sets a property by dotted path. Missing properties are ignored (the build has no such field).</summary>
    public static void Set(object target, string path, object? value)
    {
        var parts = path.Split('.');
        foreach (var part in parts[..^1])
        {
            target = target.GetType().GetProperty(part)!.GetValue(target)!;
        }

        var property = target.GetType().GetProperty(parts[^1]);
        if (property is null)
        {
            return;
        }

        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        object? converted = value is null
            ? null
            : type.IsEnum ? Enum.ToObject(type, value)
            : type.IsInstanceOfType(value) ? value
            : Convert.ChangeType(value, type);
        property.SetValue(target, converted);
    }

    private static object Get(object target, string path)
    {
        foreach (var part in path.Split('.'))
        {
            target = target.GetType().GetProperty(part)!.GetValue(target)!;
        }

        return target;
    }

    // Fills reference types with empty objects/arrays and ints with 1 (0 breaks some encoders); nullables stay null.
    private static object Fill(Type type)
    {
        if (type == typeof(byte[]))
        {
            return Array.Empty<byte>();
        }

        if (type.IsArray)
        {
            return Array.CreateInstance(type.GetElementType()!, 0);
        }

        if (type == typeof(string))
        {
            return string.Empty;
        }

        if (type.IsValueType)
        {
            return Activator.CreateInstance(type)!;
        }

        var instance = Activator.CreateInstance(type)!;
        foreach (var property in type.GetProperties().Where(p => p.CanWrite))
        {
            var propertyType = property.PropertyType;
            if (Nullable.GetUnderlyingType(propertyType) is not null)
            {
                continue;
            }

            if (!propertyType.IsValueType)
            {
                property.SetValue(instance, Fill(propertyType));
            }
            else if (propertyType == typeof(int))
            {
                property.SetValue(instance, 1);
            }
            else if (propertyType == typeof(long))
            {
                property.SetValue(instance, 1L);
            }
        }

        return instance;
    }
}
