namespace SC2AICommander.Api;

/// <summary>Settings of one <see cref="Sc2Client"/>.</summary>
public sealed record Sc2ClientOptions
{
    /// <summary>
    /// The time the connection, and every request that is not given its own, may take.
    /// <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> is no limit.
    /// </summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(120);

    /// <summary>
    /// Receives one record, as text, for every request that was sent. It can be called from several threads.
    /// Null records nothing.
    /// </summary>
    public Action<string>? Log { get; init; }

    /// <summary>Also records the whole content of each request and response.</summary>
    public bool LogContent { get; init; }
}
