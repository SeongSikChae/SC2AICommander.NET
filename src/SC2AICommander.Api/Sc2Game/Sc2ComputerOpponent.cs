using SC2APIProtocol;

namespace SC2AICommander.Api;

/// <summary>The built-in AI a game is played against.</summary>
public sealed record Sc2ComputerOpponent
{
    public required Race Race { get; init; }

    public required Difficulty Difficulty { get; init; }

    public AIBuild Build { get; init; } = AIBuild.RandomBuild;
}
