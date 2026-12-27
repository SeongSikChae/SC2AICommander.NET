namespace SC2AICommander.Api;

/// <summary>
/// One SC2 launched with its API listening on <c>127.0.0.1</c>. SC2 ends when the launching program ends;
/// dropping the object does not end it.
/// </summary>
public sealed class Sc2Process
{
    private readonly ISc2Process _process;

    private Sc2Process(ISc2Process process) => _process = process;

    /// <summary>The API port: connect to <c>ws://127.0.0.1:&lt;Port&gt;/sc2api</c>.</summary>
    public int Port => _process.Port;

    public int ProcessId => _process.ProcessId;

    public int BaseBuild => _process.BaseBuild;

    /// <summary>Launches SC2 and waits until it answers the API.</summary>
    /// <exception cref="Sc2LaunchException">SC2 could not be launched or did not become ready.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The build number or the timeout is zero or less.</exception>
    /// <exception cref="OperationCanceledException">Canceled before SC2 was ready.</exception>
    /// <exception cref="InvalidOperationException">The runtime implementation is not part of the program.</exception>
    public static async Task<Sc2Process> StartAsync(
        Sc2LaunchOptions? options = null, CancellationToken cancellationToken = default)
    {
        var process = await Sc2ProcessLoader
            .StartAsync(options ?? new Sc2LaunchOptions(), cancellationToken)
            .ConfigureAwait(false);
        return new Sc2Process(process);
    }

    /// <summary>
    /// Ends this SC2 by sending quit, and kills it when it has not ended after ten seconds. SC2 accepts one
    /// connection at a time, so close your own connection (or send quit on it) to avoid the kill.
    /// </summary>
    public Task<Sc2StopResult> StopAsync() => _process.StopAsync();
}
