using SC2AICommander.Core;
using SC2AICommander.GameData;
using SC2APIProtocol;

namespace SC2AICommander.Observations;

/// <summary>
/// Follows one game through the eyes of one player and gives a game state for each observation. Make one for each
/// game and player. Not for use by several threads at a time.
/// </summary>
public sealed class GameStateBuilder
{
    private const int CommandCenterType = 18;
    private const int NexusType = 59;
    private const int HatcheryType = 86;

    private readonly int _opponentId;
    private readonly Size2DI _mapSize;
    private readonly PlayerRace _ownRace;
    private readonly PlayerRace _enemyRace;
    private readonly MapRect _playableArea;
    private readonly Grid<bool> _pathing;
    private readonly Grid<bool> _placement;
    private readonly Grid<float> _terrainHeight;
    private readonly IReadOnlyList<MapPoint> _enemyStartLocations;

    // What the rules of UnitMemory do not carry, for every unit that has been shown.
    private readonly Dictionary<uint, UnitTrace> _traces = [];

    private UnitMemory _memory = UnitMemory.Empty;
    private int? _lastLoop;

    // Made from the first observation that is applied.
    private GameMap? _map;

    /// <param name="gameInfo">The game information received after joining or starting a replay.</param>
    /// <param name="playerId">The number of the player whose observations are applied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="gameInfo"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The players are not <paramref name="playerId"/> and one opponent, or a needed part is missing or has the wrong
    /// shape.
    /// </exception>
    public GameStateBuilder(ResponseGameInfo gameInfo, uint playerId)
    {
        ArgumentNullException.ThrowIfNull(gameInfo);
        RequiredParts.CheckGameInfo(gameInfo, playerId);

        var own = gameInfo.PlayerInfo.Single(player => player.PlayerId == playerId);
        var enemy = gameInfo.PlayerInfo.Single(player => player.PlayerId != playerId);
        _opponentId = (int)enemy.PlayerId;
        _ownRace = RaceOf(own);
        _enemyRace = RaceOf(enemy);

        var start = gameInfo.StartRaw;
        _mapSize = start.MapSize.Clone();
        var area = start.PlayableArea;
        _playableArea = new MapRect(area.P0.X, area.P0.Y, area.P1.X, area.P1.Y);
        _pathing = GridReader.ReadBits(start.PathingGrid);
        _placement = GridReader.ReadBits(start.PlacementGrid);
        _terrainHeight = GridReader.ReadBytes(start.TerrainHeight, value => (value * 32f / 255f) - 16f);
        _enemyStartLocations = [.. start.StartLocations.Select(point => new MapPoint(point.X, point.Y))];
    }

    /// <summary>
    /// Applies the next observation of the game. Give every observation that was received, in order. A rejected one
    /// changes nothing.
    /// </summary>
    /// <returns>The state after the observation. Later calls do not change it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="observation"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The game has ended, the game loop is before that of the last observation, or a needed part is missing or has the
    /// wrong shape.
    /// </exception>
    public GameState Apply(ResponseObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        RequiredParts.CheckObservation(observation, _mapSize);
        var current = observation.Observation;
        var loop = (int)current.GameLoop;
        if (loop < _lastLoop)
        {
            throw new ArgumentException(
                $"The game loop {loop} is before the last one, {_lastLoop}.", nameof(observation));
        }

        var raw = current.RawData;
        var visibility = GridReader.ReadBytes(raw.MapState.Visibility, VisibilityOf);
        var creep = GridReader.ReadBits(raw.MapState.Creep);
        var sightings = UnitMemoryRules.ReadSightings(raw, _memory, _opponentId);
        var step = new MemoryStep(loop, visibility, _memory, sightings);
        var own = UnitMemoryRules.NextOwn(step);
        var others = UnitMemoryRules.NextOthers(step);
        var snapshots = UnitMemoryRules.ReadSnapshots(step);
        var map = _map ?? CreateMap(sightings);

        var shownLines = LinesByTag(raw, UnitMemoryRules.IsShownUnit, UnitMemoryRules.UnitTag);
        var snapshotLines = LinesByTag(raw, UnitMemoryRules.IsSnapshot, tag => tag);
        var pairedLines = snapshots.Pairs.ToDictionary(pair => pair.Tag, pair => snapshotLines[pair.Snapshot]);

        var ownUnits = own
            .Select(unit => OwnUnit(unit, shownLines.GetValueOrDefault(unit.Tag), loop))
            .ToList();
        var otherUnits = others.ToLookup(
            unit => unit.Side,
            unit => OtherUnit(
                unit, shownLines.GetValueOrDefault(unit.Tag), pairedLines.GetValueOrDefault(unit.Tag), loop));

        var state = new GameState
        {
            GameLoop = loop,
            OwnRace = _ownRace,
            EnemyRace = _enemyRace,
            OwnUnits = ownUnits,
            EnemyUnits = [.. otherUnits[Side.Enemy]],
            NeutralUnits = [.. otherUnits[Side.Neutral]],
            UnidentifiedEnemies = Unidentified(snapshots, Side.Enemy),
            UnidentifiedNeutrals = Unidentified(snapshots, Side.Neutral),
            Economy = EconomyOf(current),
            FinishedUpgrades = (raw.Player?.UpgradeIds ?? []).Select(id => (int)id).ToHashSet(),
            Map = map,
            Visibility = visibility,
            Creep = creep,
        };

        _memory = new UnitMemory(own, others, snapshots.Linked);
        _lastLoop = loop;
        _map = map;
        return state;
    }

    private static PlayerRace RaceOf(PlayerInfo player) =>
        (player.HasRaceActual ? player.RaceActual : player.RaceRequested) switch
        {
            Race.Terran => PlayerRace.Terran,
            Race.Zerg => PlayerRace.Zerg,
            Race.Protoss => PlayerRace.Protoss,
            _ => PlayerRace.Unknown,
        };

    private static CellVisibility VisibilityOf(byte value) => value switch
    {
        2 => CellVisibility.Visible,
        1 => CellVisibility.Seen,
        _ => CellVisibility.Unseen,
    };

    private static Dictionary<TTag, Unit> LinesByTag<TTag>(
        ObservationRaw raw, Func<DisplayType, ulong, bool> isWanted, Func<ulong, TTag> key)
        where TTag : notnull
    {
        var lines = new Dictionary<TTag, Unit>();
        foreach (var unit in raw.Units.Where(unit => isWanted(unit.DisplayType, unit.Tag)))
        {
            lines.TryAdd(key(unit.Tag), unit);
        }

        return lines;
    }

    private static Economy EconomyOf(Observation current)
    {
        var common = current.PlayerCommon;
        var score = current.Score.ScoreDetails;
        return new Economy
        {
            Minerals = (int)common.Minerals,
            Vespene = (int)common.Vespene,
            SupplyUsed = (int)common.FoodUsed,
            SupplyCap = (int)common.FoodCap,
            WorkerCount = (int)common.FoodWorkers,
            MineralRate = score.CollectionRateMinerals,
            VespeneRate = score.CollectionRateVespene,
        };
    }

    private static IReadOnlyList<SnapshotState> Unidentified(SnapshotReading snapshots, Side side) =>
    [
        .. snapshots.Unidentified.Where(snapshot => snapshot.Side == side).Select(snapshot => new SnapshotState
        {
            ApiTag = snapshot.Tag,
            Type = snapshot.Type,
            IsCompleted = snapshot.IsComplete,
            Position = new MapPoint(snapshot.X, snapshot.Y),
        }),
    ];

    private static Vitals? VitalsOf(Unit? line) => line is { HasHealthMax: true }
        ? new Vitals
        {
            Health = line.Health,
            HealthMax = line.HealthMax,
            Shield = line.Shield,
            ShieldMax = line.ShieldMax,
            Energy = line.Energy,
            EnergyMax = line.EnergyMax,
        }
        : null;

    private UnitState OwnUnit(LiveUnit unit, Unit? line, int loop)
    {
        var trace = Trace(unit.Tag, unit.IsComplete, line, null, loop);
        var state = new UnitState
        {
            Tag = unit.Tag,
            ApiTag = trace.ApiTag,
            Type = unit.Type,
            Owner = unit.Owner,
            IsCompleted = unit.IsComplete,
            HasBeenCompleted = trace.HasBeenCompleted,
            BuildProgress = trace.BuildProgress,
            LastSeenLoop = trace.LineLoop,
            LastSeenPlace = LastSeenPlace.Unchecked,
        };
        return line is null
            ? state
            : state with
            {
                Position = new MapPoint(line.Pos.X, line.Pos.Y),
                Vitals = VitalsOf(line),
                Orders =
                [
                    .. line.Orders.Select(order => new UnitOrderState
                    {
                        AbilityId = (int)order.AbilityId,
                        Progress = order.Progress,
                    }),
                ],
                IsPowered = line.IsPowered,
                AddOnTag = line.AddOnTag == 0 ? null : UnitMemoryRules.UnitTag(line.AddOnTag),
                AssignedHarvesters = line.AssignedHarvesters,
                IdealHarvesters = line.IdealHarvesters,
            };
    }

    private UnitState OtherUnit(RememberedUnit unit, Unit? line, Unit? pairedSnapshot, int loop)
    {
        var trace = Trace(unit.Tag, unit.IsComplete, line, pairedSnapshot, loop);
        return new UnitState
        {
            Tag = unit.Tag,
            ApiTag = trace.ApiTag,
            Type = unit.Type,
            Owner = unit.Owner,
            IsCompleted = unit.IsComplete,
            HasBeenCompleted = trace.HasBeenCompleted,
            BuildProgress = trace.BuildProgress,
            Position = new MapPoint(unit.X, unit.Y),
            LastSeenLoop = unit.Seen,
            LastSeenPlace = unit.Place,
            Vitals = VitalsOf(line),
        };
    }

    // A unit is in memory only once a line has shown it, so there is a trace when there is no line.
    private UnitTrace Trace(uint tag, bool isComplete, Unit? line, Unit? pairedSnapshot, int loop)
    {
        var before = _traces.GetValueOrDefault(tag);
        var progress = line is { HasBuildProgress: true } ? line.BuildProgress
            : pairedSnapshot is { HasBuildProgress: true } ? pairedSnapshot.BuildProgress
            : before?.BuildProgress;
        var trace = new UnitTrace(
            line?.Tag ?? before!.ApiTag,
            line is null ? before!.LineLoop : loop,
            progress,
            isComplete || before is { HasBeenCompleted: true });
        _traces[tag] = trace;
        return trace;
    }

    private GameMap CreateMap(Sightings sightings)
    {
        var townHalls = sightings.Shown
            .Where(unit => unit.Side == Side.Own && unit.Type is CommandCenterType or NexusType or HatcheryType)
            .ToList();
        var neutrals = sightings.Shown
            .Where(unit => unit.Side == Side.Neutral)
            .Select(unit => (unit.Type, Center: new MapPoint(unit.X, unit.Y)))
            .Concat(sightings.Snapshots
                .Where(snapshot => snapshot.Side == Side.Neutral)
                .Select(snapshot => (snapshot.Type, Center: new MapPoint(snapshot.X, snapshot.Y))));
        var resources = new List<(int Type, Resource Resource)>();
        foreach (var (type, center) in neutrals)
        {
            var data = GameDataTable.Default.GetUnit(type);
            if (data is { HasVespene: true } or { HasMinerals: true })
            {
                var kind = data.HasVespene ? ResourceKind.Geyser : ResourceKind.Mineral;
                resources.Add((type, new Resource(kind, center)));
            }
        }

        var groups = ResourceClusters.Group(resources);
        var places = ExpansionLocator.Locate(
            _placement, groups.Walls.Count > 0 ? [.. groups.Clusters, groups.Walls] : groups.Clusters);
        return new GameMap
        {
            PlayableArea = _playableArea,
            Pathing = _pathing,
            Placement = _placement,
            TerrainHeight = _terrainHeight,
            OwnStartLocation = townHalls is [var townHall] ? new MapPoint(townHall.X, townHall.Y) : null,
            EnemyStartLocations = _enemyStartLocations,
            // The places of the walls come last and are dropped.
            Expansions = [.. places.Take(groups.Clusters.Count).OfType<MapPoint>()],
        };
    }

    /// <param name="LineLoop">The game loop of the last observation that had a line of the unit.</param>
    private sealed record UnitTrace(ulong ApiTag, int LineLoop, float? BuildProgress, bool HasBeenCompleted);
}
