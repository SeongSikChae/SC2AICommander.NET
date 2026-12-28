namespace SC2AICommander.Api;

/// <summary>What a game as a whole is created with.</summary>
public sealed record Sc2GameSettings
{
    /// <summary>The map file. SC2 takes a relative path from the <c>Maps</c> folder of its installation.</summary>
    public required string MapPath { get; init; }

    /// <summary>The game runs on its own. Otherwise it moves only as far as it is stepped.</summary>
    public bool Realtime { get; init; }
}
