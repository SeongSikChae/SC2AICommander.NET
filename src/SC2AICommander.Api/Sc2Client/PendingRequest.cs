using System.Diagnostics;
using SC2APIProtocol;

namespace SC2AICommander.Api;

/// <summary>One request from the call to its result. It ends once, whether it was sent or not.</summary>
/// <param name="request">The copy of the caller's request that is sent.</param>
/// <param name="calledAt">The <see cref="Stopwatch"/> timestamp the time limit counts from.</param>
internal sealed class PendingRequest(
    Request request, long calledAt, TimeSpan limit, CancellationToken cancellationToken)
{
    private volatile Stage _stage;
    private volatile bool _sent;

    private enum Stage
    {
        Queued,
        Sent,
        Ended,
    }

    public Request Request { get; } = request;

    public long CalledAt { get; } = calledAt;

    public TimeSpan Limit { get; } = limit;

    public CancellationToken CancellationToken { get; } = cancellationToken;

    /// <summary>What the caller waits for.</summary>
    public TaskCompletionSource<Response> Completion { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Done when the next request may be sent: the answer of this one came, or none is waited for any more.
    /// The caller giving up does not complete it.
    /// </summary>
    public TaskCompletionSource Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool IsAwaitingAnswer => _sent && !Answer.Task.IsCompleted;

    public bool IsEnded => _stage == Stage.Ended;

    public bool IsOverdue => Limit != Timeout.InfiniteTimeSpan && Stopwatch.GetElapsedTime(CalledAt) >= Limit;

    /// <summary>The length of the sent message.</summary>
    public int Size { get; private set; }

    public long SentAt { get; private set; }

    /// <summary>Takes the request for sending. False when it ended before that.</summary>
    public bool TryStartSending(int size)
    {
        Size = size;
        SentAt = Stopwatch.GetTimestamp();
        if (Interlocked.CompareExchange(ref _stage, Stage.Sent, Stage.Queued) != Stage.Queued)
        {
            return false;
        }

        _sent = true;
        return true;
    }

    /// <summary>True for the one caller that may set the result.</summary>
    /// <param name="wasSent">Whether the request had been taken for sending.</param>
    public bool TryEnd(out bool wasSent)
    {
        var previous = Interlocked.Exchange(ref _stage, Stage.Ended);
        wasSent = previous == Stage.Sent;
        return previous != Stage.Ended;
    }

    // SC2 answers with the field of the request, or with an error and nothing else.
    public bool IsAnsweredBy(Response response) =>
        response.Id == Request.Id
        && ((int)response.ResponseCase == (int)Request.RequestCase || response.Error.Count > 0);
}
