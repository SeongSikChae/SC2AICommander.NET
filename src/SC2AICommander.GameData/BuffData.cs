namespace SC2AICommander.GameData;

/// <summary>Definition of one buff.</summary>
public sealed class BuffData
{
    internal BuffData(int id, string name)
    {
        Id = id;
        Name = name;
    }

    public int Id { get; }

    public string Name { get; }
}
