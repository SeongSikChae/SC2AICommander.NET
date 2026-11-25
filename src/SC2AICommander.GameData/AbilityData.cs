namespace SC2AICommander.GameData;

/// <summary>Definition of one ability.</summary>
public sealed class AbilityData
{
    internal AbilityData(
        int id, string linkName, int linkIndex, string buttonName, string friendlyName,
        int? remapsToAbilityId, bool available)
    {
        Id = id;
        LinkName = linkName;
        LinkIndex = linkIndex;
        ButtonName = buttonName;
        FriendlyName = friendlyName;
        RemapsToAbilityId = remapsToAbilityId;
        Available = available;
    }

    public int Id { get; }

    public string LinkName { get; }

    public int LinkIndex { get; }

    public string ButtonName { get; }

    public string FriendlyName { get; }

    public int? RemapsToAbilityId { get; }

    public bool Available { get; }
}
