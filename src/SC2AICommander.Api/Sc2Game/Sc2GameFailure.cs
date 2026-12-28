namespace SC2AICommander.Api;

/// <summary>
/// Why a <see cref="Sc2Game"/> refused or could not finish an operation. Failures of SC2 and of the connection come
/// as <see cref="Sc2ClientException"/>.
/// </summary>
public enum Sc2GameFailure
{
    /// <summary>The game has ended, so it cannot be advanced.</summary>
    GameEnded = 0,

    /// <summary>The game was left, so it can be neither advanced nor saved.</summary>
    GameLeft = 1,

    /// <summary>There already is a file where the replay is to be saved.</summary>
    ReplayFileExists = 2,

    /// <summary>The replay could not be written to a file.</summary>
    ReplayNotWritten = 3,
}
