namespace SC2AICommander.GameData;

/// <summary>Unit, ability, upgrade, buff and effect definitions of one SC2 build. Safe to read from many threads.</summary>
public sealed class GameDataTable
{
    private const string ResourceName = "SC2AICommander.GameData.game-data-97563.json";

    private static readonly Lazy<GameDataTable> DefaultTable = new(LoadDefault);

    private readonly UnitTypeData[] _units;
    private readonly AbilityData[] _abilities;
    private readonly UpgradeData[] _upgrades;
    private readonly BuffData[] _buffs;
    private readonly EffectData[] _effects;
    private readonly Dictionary<string, UnitTypeData> _unitsByName;
    private readonly Dictionary<string, UpgradeData> _upgradesByName;
    private readonly Dictionary<string, BuffData> _buffsByName;

    internal GameDataTable(GameDataParser.Parsed p)
    {
        GameVersion = p.GameVersion;
        DataVersion = p.DataVersion;
        DataBuild = p.DataBuild;
        BaseBuild = p.BaseBuild;
        _units = p.Units;
        _abilities = p.Abilities;
        _upgrades = p.Upgrades;
        _buffs = p.Buffs;
        _effects = p.Effects;
        _unitsByName = ByName(_units, u => u.Name, "unit");
        _upgradesByName = ByName(_upgrades, u => u.Name, "upgrade");
        _buffsByName = ByName(_buffs, b => b.Name, "buff");
    }

    /// <summary>Table built from the embedded build 97563 game data file.</summary>
    public static GameDataTable Default => DefaultTable.Value;

    public string GameVersion { get; }

    public string DataVersion { get; }

    public int DataBuild { get; }

    public int BaseBuild { get; }

    public IReadOnlyList<UnitTypeData> Units => _units;

    public IReadOnlyList<UpgradeData> Upgrades => _upgrades;

    public IReadOnlyList<AbilityData> Abilities => _abilities;

    public IReadOnlyList<BuffData> Buffs => _buffs;

    public IReadOnlyList<EffectData> Effects => _effects;

    internal static GameDataTable Load(Stream stream) => new(GameDataParser.Parse(stream));

    public UnitTypeData? GetUnit(int id) => At(_units, id);

    public UnitTypeData? FindUnit(string name) => Find(_unitsByName, name);

    public UpgradeData? GetUpgrade(int id) => At(_upgrades, id);

    public UpgradeData? FindUpgrade(string name) => Find(_upgradesByName, name);

    public AbilityData? GetAbility(int id) => At(_abilities, id);

    public BuffData? GetBuff(int id) => At(_buffs, id);

    public BuffData? FindBuff(string name) => Find(_buffsByName, name);

    public EffectData? GetEffect(int id) => At(_effects, id);

    private static GameDataTable LoadDefault()
    {
        using var stream = typeof(GameDataTable).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException("The embedded game data file is missing.");
        return Load(stream);
    }

    private static T? At<T>(T[] list, int id) where T : class
        => id >= 0 && id < list.Length ? list[id] : null;

    private static T? Find<T>(Dictionary<string, T> map, string name) where T : class
    {
        ArgumentNullException.ThrowIfNull(name);
        return map.TryGetValue(name, out var v) ? v : null;
    }

    private static Dictionary<string, T> ByName<T>(T[] list, Func<T, string> name, string kind)
    {
        var map = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var item in list)
        {
            var n = name(item);
            if (n.Length == 0)
            {
                continue;
            }

            if (!map.TryAdd(n, item))
            {
                throw new InvalidDataException($"Invalid game data file: duplicate {kind} name '{n}'.");
            }
        }

        return map;
    }
}
