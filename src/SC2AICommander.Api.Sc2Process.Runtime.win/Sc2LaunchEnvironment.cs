namespace SC2AICommander.Api;

/// <summary>The outside values a launch depends on. Tests replace them.</summary>
internal sealed record Sc2LaunchEnvironment
{
    /// <summary>The user's documents folder, or an empty string when there is none.</summary>
    public string DocumentsFolder { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    public Func<int> NextPortCandidate { get; init; } = Sc2PortReservations.NextFreeCandidate;

    public Func<IReadOnlyList<TcpListenerRow>> ReadTcpListeners { get; init; } = NativeMethods.ReadTcpListeners;
}
