namespace SC2AICommander.Api;

/// <summary>One launched SC2, as the OS specific runtime implements it.</summary>
internal interface ISc2Process
{
    int Port { get; }

    int ProcessId { get; }

    int BaseBuild { get; }

    Task<Sc2StopResult> StopAsync();
}
