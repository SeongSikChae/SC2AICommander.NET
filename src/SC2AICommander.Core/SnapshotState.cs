namespace SC2AICommander.Core;

/// <summary>A snapshot whose unit is not known.</summary>
public sealed record SnapshotState
{
    /// <summary>The tag of the snapshot. It is not the tag of a unit and may change between observations.</summary>
    public required ulong ApiTag { get; init; }

    public required int Type { get; init; }

    public required bool IsCompleted { get; init; }

    public required MapPoint Position { get; init; }
}
