namespace SC2AICommander.Api;

/// <summary>Why a <see cref="Sc2Client"/> operation failed.</summary>
public enum Sc2ClientFailure
{
    /// <summary>No connection could be made.</summary>
    ConnectFailed = 0,

    /// <summary>The connection is gone, so this client can send nothing more.</summary>
    ConnectionLost = 1,

    /// <summary>
    /// The time limit passed. A connected client stays usable; a connection attempt leaves no client.
    /// </summary>
    Timeout = 2,

    /// <summary>The request cannot be made in the current status and was not sent.</summary>
    NotAllowedInStatus = 3,

    /// <summary>SC2 answered with an error.</summary>
    RequestFailed = 4,
}
