namespace SC2AICommander.Replay;

/// <summary>A player listed in the replay details.</summary>
public sealed class ReplayPlayer
{
    internal ReplayPlayer(
        string name,
        Race race,
        string raceText,
        PlayerResult result,
        int teamId,
        PlayerControl control,
        int? mmr)
    {
        Name = name;
        Race = race;
        RaceText = raceText;
        Result = result;
        TeamId = teamId;
        Control = control;
        Mmr = mmr;
    }

    public string Name { get; }

    public Race Race { get; }

    public string RaceText { get; }

    public PlayerResult Result { get; }

    public int TeamId { get; }

    public PlayerControl Control { get; }

    public int? Mmr { get; }
}
