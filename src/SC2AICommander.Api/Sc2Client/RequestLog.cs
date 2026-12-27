using System.Diagnostics;
using System.Globalization;
using System.Text;
using SC2APIProtocol;

namespace SC2AICommander.Api;

/// <summary>How a sent request ended.</summary>
internal enum RequestOutcome
{
    Success,
    RequestFailed,
    Timeout,
    Canceled,
    ConnectionLost,
    Closed,
}

/// <summary>The response a sent request got.</summary>
/// <param name="Size">The length of the received message.</param>
internal sealed record ReceivedResponse(Response Response, int Size, IReadOnlyList<string> Errors);

/// <summary>Writes the record of one sent request as a line of text.</summary>
internal static class RequestLog
{
    /// <param name="status">The last status received, or zero when none was.</param>
    public static string Format(
        PendingRequest request,
        RequestOutcome outcome,
        Status status,
        ReceivedResponse? received,
        bool includeContent)
    {
        var elapsed = Stopwatch.GetElapsedTime(request.SentAt).TotalMilliseconds;
        var statusName = status == 0 ? "none" : status.ToString();
        var line = new StringBuilder();
        line.Append(
            CultureInfo.InvariantCulture,
            $"request={request.Request.RequestCase} id={request.Request.Id} requestBytes={request.Size}");
        line.Append(CultureInfo.InvariantCulture, $" elapsedMs={elapsed:F1} outcome={outcome} status={statusName}");

        if (received is not null)
        {
            var errors = string.Join("; ", received.Errors).ReplaceLineEndings(" ");
            line.Append(CultureInfo.InvariantCulture, $" responseBytes={received.Size} errors=[{errors}]");
        }

        if (includeContent)
        {
            line.Append(" requestContent=").Append(request.Request);
            if (received is not null)
            {
                line.Append(" responseContent=").Append(received.Response);
            }
        }

        return line.ToString();
    }
}
