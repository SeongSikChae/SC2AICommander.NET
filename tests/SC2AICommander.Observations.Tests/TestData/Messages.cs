using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Observations.Tests.TestData;

/// <summary>Makes game information and observations. Player 1 observes, player 2 is the opponent.</summary>
internal static class Messages
{
    public const uint Me = 1;
    public const uint Opponent = 2;
    public const int NeutralOwner = 16;

    public const int Size = 32;

    public static ImageData Bits(int width, int height, Func<int, int, bool> cell)
    {
        var data = new byte[((width * height) + 7) / 8];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var i = (y * width) + x;
                if (cell(x, y))
                {
                    data[i / 8] |= (byte)(0x80 >> (i % 8));
                }
            }
        }

        return Image(width, height, 1, data);
    }

    public static ImageData Bytes(int width, int height, Func<int, int, byte> cell)
    {
        var data = new byte[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                data[(y * width) + x] = cell(x, y);
            }
        }

        return Image(width, height, 8, data);
    }

    public static ImageData Image(int width, int height, int bitsPerPixel, byte[] data) => new()
    {
        BitsPerPixel = bitsPerPixel,
        Size = new Size2DI { X = width, Y = height },
        Data = ByteString.CopyFrom(data),
    };

    public static ResponseGameInfo GameInfo(int width = Size, int height = Size, Func<int, int, bool>? placement = null)
    {
        var info = new ResponseGameInfo
        {
            StartRaw = new StartRaw
            {
                MapSize = new Size2DI { X = width, Y = height },
                PathingGrid = Bits(width, height, (_, _) => true),
                PlacementGrid = Bits(width, height, placement ?? ((_, _) => true)),
                TerrainHeight = Bytes(width, height, (_, _) => 127),
                PlayableArea = new RectangleI
                {
                    P0 = new PointI { X = 0, Y = 0 },
                    P1 = new PointI { X = width, Y = height },
                },
                StartLocations = { new Point2D { X = width - 3.5f, Y = height - 3.5f } },
            },
        };
        info.PlayerInfo.Add(Player(Me, Race.Terran, Race.Terran));
        info.PlayerInfo.Add(Player(Opponent, Race.Zerg, null));
        return info;
    }

    public static PlayerInfo Player(uint id, Race requested, Race? actual)
    {
        var player = new PlayerInfo { PlayerId = id, RaceRequested = requested };
        if (actual is { } race)
        {
            player.RaceActual = race;
        }

        return player;
    }

    /// <summary>An observation with nothing in view, no creep and the units.</summary>
    public static ResponseObservation Observation(uint loop, params Unit[] units) =>
        Observation(loop, Size, Size, units);

    public static ResponseObservation Observation(uint loop, int width, int height, params Unit[] units) => new()
    {
        Observation = new Observation
        {
            GameLoop = loop,
            PlayerCommon = new PlayerCommon { PlayerId = Me },
            Score = new Score { ScoreDetails = new ScoreDetails() },
            RawData = new ObservationRaw
            {
                Player = new PlayerRaw(),
                MapState = new MapState
                {
                    Visibility = Bytes(width, height, (_, _) => 0),
                    Creep = Bits(width, height, (_, _) => false),
                },
                Units = { units },
            },
        },
    };

    /// <summary>Puts the cells in view. The other cells of a visibility value 1 have been seen.</summary>
    public static ResponseObservation InView(this ResponseObservation observation, params (int X, int Y)[] cells)
    {
        var map = observation.Observation.RawData.MapState;
        var size = map.Visibility.Size;
        map.Visibility = Bytes(size.X, size.Y, (x, y) => (byte)(cells.Contains((x, y)) ? 2 : 1));
        return observation;
    }

    public static ResponseObservation Dead(this ResponseObservation observation, params ulong[] tags)
    {
        observation.Observation.RawData.Event = new Event { DeadUnits = { tags } };
        return observation;
    }

    public static Unit Own(ulong tag, int type, float x, float y, float? progress = 1) =>
        Line(DisplayType.Visible, Alliance.Self, (int)Me, tag, type, x, y, progress);

    public static Unit Enemy(ulong tag, int type, float x, float y, float? progress = 1) =>
        Line(DisplayType.Visible, Alliance.Enemy, (int)Opponent, tag, type, x, y, progress);

    public static Unit Neutral(ulong tag, int type, float x, float y, float? progress = 1) =>
        Line(DisplayType.Visible, Alliance.Neutral, NeutralOwner, tag, type, x, y, progress);

    public static Unit EnemySnapshot(ulong tag, int type, float x, float y, float? progress = 1) =>
        Line(DisplayType.Snapshot, Alliance.Enemy, (int)Opponent, tag, type, x, y, progress);

    public static Unit NeutralSnapshot(ulong tag, int type, float x, float y, float? progress = 1) =>
        Line(DisplayType.Snapshot, Alliance.Neutral, NeutralOwner, tag, type, x, y, progress);

    public static Unit Line(
        DisplayType display, Alliance alliance, int owner, ulong tag, int type, float x, float y, float? progress)
    {
        var unit = new Unit
        {
            DisplayType = display,
            Alliance = alliance,
            Owner = owner,
            Tag = tag,
            UnitType = (uint)type,
            Pos = new Point { X = x, Y = y },
        };
        if (progress is { } value)
        {
            unit.BuildProgress = value;
        }

        return unit;
    }

    public static Unit WithHealth(this Unit unit, float health, float healthMax)
    {
        unit.Health = health;
        unit.HealthMax = healthMax;
        return unit;
    }

    public static UnitOrder Order(uint abilityId, float? progress = null)
    {
        var order = new UnitOrder { AbilityId = abilityId };
        if (progress is { } value)
        {
            order.Progress = value;
        }

        return order;
    }
}
