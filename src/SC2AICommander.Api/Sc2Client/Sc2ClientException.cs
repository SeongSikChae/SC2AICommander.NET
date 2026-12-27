using SC2APIProtocol;

namespace SC2AICommander.Api;

/// <summary>A connection or a request of a <see cref="Sc2Client"/> failed.</summary>
public sealed class Sc2ClientException : Exception
{
    internal Sc2ClientException(
        Sc2ClientFailure failure,
        string message,
        Status? status = null,
        IReadOnlyList<string>? errors = null,
        Response? response = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Failure = failure;
        Status = status;
        Errors = errors ?? [];
        Response = response;
    }

    public Sc2ClientFailure Failure { get; }

    /// <summary>
    /// The status of the client when the failure was reported, which for
    /// <see cref="Sc2ClientFailure.RequestFailed"/> is the status of the response. Null when connecting failed.
    /// </summary>
    public Status? Status { get; }

    /// <summary>
    /// The errors SC2 answered with for <see cref="Sc2ClientFailure.RequestFailed"/>, otherwise empty. The error
    /// of the response type, with its details, comes first.
    /// </summary>
    public IReadOnlyList<string> Errors { get; }

    /// <summary>The response of SC2 for <see cref="Sc2ClientFailure.RequestFailed"/>, otherwise null.</summary>
    public Response? Response { get; }
}
