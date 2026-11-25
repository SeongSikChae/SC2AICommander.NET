namespace SC2AICommander.GameData;

/// <summary>Definition of one effect.</summary>
public sealed class EffectData
{
    internal EffectData(int id, string name, string friendlyName, double radius)
    {
        Id = id;
        Name = name;
        FriendlyName = friendlyName;
        Radius = radius;
    }

    public int Id { get; }

    public string Name { get; }

    public string FriendlyName { get; }

    public double Radius { get; }
}
