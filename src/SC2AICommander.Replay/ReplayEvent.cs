namespace SC2AICommander.Replay;

/// <summary>Build independent view of one replay event.</summary>
public sealed class ReplayEvent
{
    internal ReplayEvent(
        ReplayEventKind kind,
        int eventId,
        string name,
        long gameLoop,
        int? userId,
        object? body)
    {
        Kind = kind;
        EventId = eventId;
        Name = name;
        GameLoop = gameLoop;
        UserId = userId;
        Body = body;
    }

    public ReplayEventKind Kind { get; }

    public int EventId { get; }

    public string Name { get; }

    public long GameLoop { get; }

    /// <summary>User id of game and message events; null for tracker events.</summary>
    public int? UserId { get; }

    /// <summary>Build specific body object decoded by the package.</summary>
    public object? Body { get; }
}
