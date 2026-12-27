namespace SC2AICommander.Api;

/// <summary>How a launched SC2 ended.</summary>
public enum Sc2StopResult
{
    /// <summary>SC2 ended without <see cref="Sc2Process.StopAsync"/> killing it.</summary>
    Exited = 0,

    /// <summary><see cref="Sc2Process.StopAsync"/> killed SC2.</summary>
    Killed = 1,
}
