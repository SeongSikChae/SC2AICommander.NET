using SC2APIProtocol;

namespace SC2AICommander.Api;

/// <summary>What one side that this program controls plays with.</summary>
public sealed record Sc2PlayerOptions
{
    public required Race Race { get; init; }

    /// <summary>
    /// The game loops one advance moves the game by. In a realtime game it is the least number of loops between the
    /// observations of two advances.
    /// </summary>
    public int StepSize { get; init; } = 4;
}
