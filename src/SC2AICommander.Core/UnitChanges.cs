namespace SC2AICommander.Core;

/// <summary>The units that were created, died and completed between two states, by tag in ascending order.</summary>
public sealed record UnitChanges
{
    private readonly IReadOnlyList<uint> _created = [];
    private readonly IReadOnlyList<uint> _died = [];
    private readonly IReadOnlyList<uint> _completed = [];

    public required IReadOnlyList<uint> Created
    {
        get => _created;
        init => _created = Array.AsReadOnly(value.ToArray());
    }

    public required IReadOnlyList<uint> Died
    {
        get => _died;
        init => _died = Array.AsReadOnly(value.ToArray());
    }

    /// <summary>Includes units that were created already complete.</summary>
    public required IReadOnlyList<uint> Completed
    {
        get => _completed;
        init => _completed = Array.AsReadOnly(value.ToArray());
    }

    /// <summary>
    /// Compares the own, enemy and neutral units of two states. For enemy and neutral units, created is "first known"
    /// and died is "no longer remembered".
    /// </summary>
    /// <param name="earlier">Null is a state without units.</param>
    /// <exception cref="ArgumentNullException"><paramref name="later"/> is null.</exception>
    public static UnitChanges Between(GameState? earlier, GameState later)
    {
        ArgumentNullException.ThrowIfNull(later);
        var before = Completions(earlier);
        var after = Completions(later);
        return new UnitChanges
        {
            Created = [.. after.Keys.Where(tag => !before.ContainsKey(tag)).Order()],
            Died = [.. before.Keys.Where(tag => !after.ContainsKey(tag)).Order()],
            Completed =
            [
                .. after.Where(unit => unit.Value && !before.GetValueOrDefault(unit.Key))
                    .Select(unit => unit.Key)
                    .Order(),
            ],
        };
    }

    // Whether each unit of the state is complete.
    private static Dictionary<uint, bool> Completions(GameState? state) =>
        state is null
            ? []
            : state.OwnUnits.Concat(state.EnemyUnits).Concat(state.NeutralUnits)
                .ToDictionary(unit => unit.Tag, unit => unit.IsCompleted);
}
