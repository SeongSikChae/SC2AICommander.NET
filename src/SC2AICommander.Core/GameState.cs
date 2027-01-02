using System.Collections.Frozen;

namespace SC2AICommander.Core;

/// <summary>
/// Everything one player knows about the game at one game loop. Each unit list is in ascending tag order, and a tag
/// is in one of them only.
/// </summary>
public sealed record GameState
{
    private readonly IReadOnlyList<UnitState> _ownUnits = [];
    private readonly IReadOnlyList<UnitState> _enemyUnits = [];
    private readonly IReadOnlyList<UnitState> _neutralUnits = [];
    private readonly IReadOnlyList<SnapshotState> _unidentifiedEnemies = [];
    private readonly IReadOnlyList<SnapshotState> _unidentifiedNeutrals = [];
    private readonly IReadOnlySet<int> _finishedUpgrades = FrozenSet<int>.Empty;

    public required int GameLoop { get; init; }

    public required PlayerRace OwnRace { get; init; }

    public required PlayerRace EnemyRace { get; init; }

    public required IReadOnlyList<UnitState> OwnUnits
    {
        get => _ownUnits;
        init => _ownUnits = Array.AsReadOnly(value.ToArray());
    }

    /// <summary>The known enemy units, including ones that are out of view.</summary>
    public required IReadOnlyList<UnitState> EnemyUnits
    {
        get => _enemyUnits;
        init => _enemyUnits = Array.AsReadOnly(value.ToArray());
    }

    public required IReadOnlyList<UnitState> NeutralUnits
    {
        get => _neutralUnits;
        init => _neutralUnits = Array.AsReadOnly(value.ToArray());
    }

    public required IReadOnlyList<SnapshotState> UnidentifiedEnemies
    {
        get => _unidentifiedEnemies;
        init => _unidentifiedEnemies = Array.AsReadOnly(value.ToArray());
    }

    public required IReadOnlyList<SnapshotState> UnidentifiedNeutrals
    {
        get => _unidentifiedNeutrals;
        init => _unidentifiedNeutrals = Array.AsReadOnly(value.ToArray());
    }

    public Economy? Economy { get; init; }

    public required IReadOnlySet<int> FinishedUpgrades
    {
        get => _finishedUpgrades;
        init => _finishedUpgrades = value.ToFrozenSet();
    }

    public required GameMap Map { get; init; }

    public Grid<CellVisibility>? Visibility { get; init; }

    /// <summary>True is creep.</summary>
    public Grid<bool>? Creep { get; init; }
}
