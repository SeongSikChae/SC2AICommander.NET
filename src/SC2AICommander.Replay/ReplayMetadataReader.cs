using System.Text;
using Biz.Bizadm.S2Protocol.NET;
using Biz.Bizadm.S2Protocol.NET.Common;
using Biz.Bizadm.S2Protocol.NET.Common.Game;

namespace SC2AICommander.Replay;

internal static class ReplayMetadataReader
{
    public static ReplayInfo Read(S2Replay replay)
    {
        var details = replay.ReadDetails();
        var initData = replay.ReadInitData();
        var header = replay.Header;

        var gameLoops = header.ElapsedGameLoops;
        var speed = (GameSpeed)details.GameSpeed;

        var mapFileName = Text(details.MapFileName);
        if (mapFileName.Length == 0)
        {
            mapFileName = Text(initData.SyncLobbyState.GameDescription?.MapFileName);
        }

        var slots = initData.SyncLobbyState.LobbyState.Slots;
        var users = initData.SyncLobbyState.UserInitialData;
        var playable = slots.Where(s => (s.Control == 2 || s.Control == 3) && s.Observe == 0).ToList();

        var detailPlayers = details.PlayerList ?? [];
        var players = new List<ReplayPlayer>(detailPlayers.Count);
        for (var i = 0; i < detailPlayers.Count; i++)
        {
            var p = detailPlayers[i];
            var raceText = Text(p.Race);
            players.Add(new ReplayPlayer(
                Text(p.Name),
                RaceNames.Normalize(raceText),
                raceText,
                p.Result switch { 1 => PlayerResult.Victory, 2 => PlayerResult.Defeat, 3 => PlayerResult.Tie, _ => PlayerResult.Unknown },
                p.TeamId,
                p.Control switch { 2 => PlayerControl.Human, 3 => PlayerControl.Computer, _ => PlayerControl.Unknown },
                ReadMmr(p, i, slots, playable, users)));
        }

        return new ReplayInfo(
            checked((int)header.Version.BaseBuild),
            replay.Protocol.BaseBuild,
            Text(details.Title),
            mapFileName.Length == 0 ? null : mapFileName,
            gameLoops,
            speed,
            TimeSpan.FromSeconds(gameLoops / (16.0 * Multiplier(speed))),
            PlayedAt(details.TimeUTC),
            players,
            ReadCacheHandles(details));
    }

    private static List<CacheHandle> ReadCacheHandles(IDetails details)
    {
        var handles = new List<CacheHandle>();
        foreach (var bytes in details.CacheHandles ?? [])
        {
            if (CacheHandle.TryParse(bytes) is { } handle)
            {
                handles.Add(handle);
            }
        }

        return handles;
    }

    private static int? ReadMmr(
        IPlayerDetails player,
        int index,
        IReadOnlyList<ILobbySlot> slots,
        List<ILobbySlot> playable,
        IReadOnlyList<IUserInitialData> users)
    {
        ILobbySlot? slot = null;
        var slotId = BuildSpecificFields.ReadInt(player, "WorkingSetSlotId");
        if (slotId is not null)
        {
            slot = slots.FirstOrDefault(s => BuildSpecificFields.ReadInt(s, "WorkingSetSlotId") == slotId);
        }
        else if (index < playable.Count)
        {
            slot = playable[index];
        }

        if (slot?.UserId is not { } userId || userId < 0 || userId >= users.Count)
        {
            return null;
        }

        return BuildSpecificFields.ReadInt(users[userId], "ScaledRating");
    }

    private static string Text(byte[]? bytes) => bytes is null ? string.Empty : Encoding.UTF8.GetString(bytes);

    private static double Multiplier(GameSpeed speed) => speed switch
    {
        GameSpeed.Slower => 0.6,
        GameSpeed.Slow => 0.8,
        GameSpeed.Normal => 1.0,
        GameSpeed.Fast => 1.2,
        GameSpeed.Faster => 1.4,
        _ => 1.0,
    };

    private static DateTime? PlayedAt(long fileTime)
    {
        if (fileTime == 0)
        {
            return null;
        }

        try
        {
            return DateTime.FromFileTimeUtc(fileTime);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
