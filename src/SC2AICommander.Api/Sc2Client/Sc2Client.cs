using System.Diagnostics;
using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api;

/// <summary>
/// One connection to a running SC2. Requests go out one at a time, each after the answer to the one before, in the
/// order they were made. It can be used from several threads.
/// </summary>
public sealed class Sc2Client : IDisposable
{
    // Task.WaitAsync refuses waits of 50 days and more.
    private static readonly TimeSpan LongestWait = TimeSpan.FromDays(1);

    // The key in the data of a failure that marks its request as taken for sending.
    private const string SentMark = "SC2AICommander.Api.Sc2Client.WasSent";

    private readonly Sc2Connection _connection;
    private readonly TimeSpan _timeout;
    private readonly Action<string>? _log;
    private readonly bool _logContent;

    private readonly Lock _gate = new();
    private readonly Queue<PendingRequest> _queue = new();
    private readonly SemaphoreSlim _queueChanged = new(0);

    // The request the sender took last.
    private PendingRequest? _current;
    private bool _isLost;
    private bool _isDisposed;

    private volatile Status _status;

    private Sc2Client(Sc2Connection connection, Sc2ClientOptions options)
    {
        _connection = connection;
        _timeout = options.Timeout;
        _log = options.Log;
        _logContent = options.LogContent;
        _ = SendQueuedAsync();
        _ = ReceiveResponsesAsync();
    }

    /// <summary>
    /// The status of the last response received. A status that changes on its own, like a game ending, shows with
    /// the next response.
    /// </summary>
    public Status Status => _status;

    /// <summary>Connects to <c>ws://host:port/sc2api</c> and learns the status with a ping.</summary>
    /// <exception cref="Sc2ClientException">No connection could be made, or not within the time limit.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The time limit is not positive.</exception>
    /// <exception cref="OperationCanceledException">Canceled before the client was connected.</exception>
    public static async Task<Sc2Client> ConnectAsync(
        string host, int port, Sc2ClientOptions? options = null, CancellationToken cancellationToken = default)
    {
        var calledAt = Stopwatch.GetTimestamp();
        ArgumentNullException.ThrowIfNull(host);
        options ??= new Sc2ClientOptions();
        ThrowIfNotPositive(options.Timeout, nameof(options));
        cancellationToken.ThrowIfCancellationRequested();

        var connection = new Sc2Connection();
        Sc2Client? client = null;
        try
        {
            var address = new UriBuilder("ws", host, port, "sc2api").Uri;
            await OpenAsync(connection, address, calledAt, options.Timeout, cancellationToken).ConfigureAwait(false);
            client = new Sc2Client(connection, options);
            await client.PingOnConnectAsync(calledAt, cancellationToken).ConfigureAwait(false);
            return client;
        }
        catch
        {
            client?.Dispose();
            connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Sends a copy of the request under an id of the client and returns the response to it. An error list on a
    /// returned response is a warning.
    /// </summary>
    /// <param name="timeout">The time this request may take, or null for the time limit of the client.</param>
    /// <exception cref="Sc2ClientException">The request was not answered successfully.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The time limit is not positive.</exception>
    /// <exception cref="OperationCanceledException">Canceled. SC2 still runs a request it has received.</exception>
    /// <exception cref="ObjectDisposedException">The client is closed.</exception>
    public async Task<Response> SendAsync(
        Request request, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        var calledAt = Stopwatch.GetTimestamp();
        ArgumentNullException.ThrowIfNull(request);
        var limit = timeout ?? _timeout;
        ThrowIfNotPositive(limit, nameof(timeout));
        var pending = new PendingRequest(request.Clone(), calledAt, limit, cancellationToken);
        Enqueue(pending);
        return await WaitForResultAsync(pending).ConfigureAwait(false);
    }

    /// <summary>Closes the connection without waiting for any answer. SC2 keeps running.</summary>
    public void Dispose()
    {
        PendingRequest[] waiting;
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            waiting = TakeWaiting();
        }

        foreach (var pending in waiting)
        {
            Fail(pending, RequestOutcome.Closed, new ObjectDisposedException(GetType().FullName));
        }

        _connection.Dispose();
    }

    /// <summary>
    /// Whether the request that ended without a response with this failure had been taken for sending, so that SC2
    /// may still run it.
    /// </summary>
    internal static bool WasSent(Exception failure) => failure.Data.Contains(SentMark);

    private static void ThrowIfNotPositive(TimeSpan limit, string parameterName)
    {
        if (limit <= TimeSpan.Zero && limit != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(parameterName, limit, "The time limit must be positive or infinite.");
        }
    }

    // Returns when the task has ended, the limit has passed since the timestamp, or the token is canceled.
    private static async Task WaitAsync(Task task, long since, TimeSpan limit, CancellationToken cancellationToken)
    {
        // A timer can fire early, so the time left is measured again after every wait.
        while (!task.IsCompleted && !cancellationToken.IsCancellationRequested)
        {
            var wait = Timeout.InfiniteTimeSpan;
            if (limit != Timeout.InfiniteTimeSpan)
            {
                var left = limit - Stopwatch.GetElapsedTime(since);
                if (left <= TimeSpan.Zero)
                {
                    return;
                }

                wait = left < LongestWait
                    ? TimeSpan.FromMilliseconds(Math.Ceiling(left.TotalMilliseconds))
                    : LongestWait;
            }

            await task.WaitAsync(wait, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private static async Task OpenAsync(
        Sc2Connection connection, Uri address, long calledAt, TimeSpan limit, CancellationToken cancellationToken)
    {
        using var abandon = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var opening = connection.ConnectAsync(address, abandon.Token);
        await WaitAsync(opening, calledAt, limit, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!opening.IsCompleted)
        {
            abandon.Cancel();
            throw ConnectTimedOut();
        }

        try
        {
            await opening.ConfigureAwait(false);
        }
        catch (Exception e)
        {
            throw ConnectFailed(e);
        }
    }

    private static Sc2ClientException ConnectFailed(Exception? cause) =>
        new(Sc2ClientFailure.ConnectFailed, "Could not connect to SC2.", innerException: cause);

    private static Sc2ClientException ConnectTimedOut() =>
        new(Sc2ClientFailure.Timeout, "Connecting to SC2 did not finish within the time limit.");

    // The answer to this ping gives the status the client starts with.
    private async Task PingOnConnectAsync(long calledAt, CancellationToken cancellationToken)
    {
        var ping = new PendingRequest(
            new Request { Ping = new RequestPing() }, calledAt, _timeout, cancellationToken);
        try
        {
            Enqueue(ping);
            var response = await WaitForResultAsync(ping).ConfigureAwait(false);
            if (response.ResponseCase != Response.ResponseOneofCase.Ping)
            {
                throw ConnectFailed(cause: null);
            }
        }
        catch (Sc2ClientException e) when (e.Failure == Sc2ClientFailure.Timeout)
        {
            throw ConnectTimedOut();
        }
        catch (Sc2ClientException e)
            when (e.Failure is Sc2ClientFailure.ConnectionLost or Sc2ClientFailure.RequestFailed)
        {
            throw ConnectFailed(e);
        }
    }

    private void Enqueue(PendingRequest pending)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            pending.CancellationToken.ThrowIfCancellationRequested();
            if (_isLost)
            {
                throw LostFailure(cause: null);
            }

            _queue.Enqueue(pending);
        }

        _queueChanged.Release();
    }

    private async Task<Response> WaitForResultAsync(PendingRequest pending)
    {
        var result = pending.Completion.Task;
        await WaitAsync(result, pending.CalledAt, pending.Limit, pending.CancellationToken).ConfigureAwait(false);
        if (!result.IsCompleted)
        {
            if (pending.CancellationToken.IsCancellationRequested)
            {
                Fail(pending, RequestOutcome.Canceled, new OperationCanceledException(pending.CancellationToken));
            }
            else
            {
                Fail(pending, RequestOutcome.Timeout, TimeoutFailure());
            }
        }

        return await result.ConfigureAwait(false);
    }

    // The only sender: a request goes out when the answer to the one before has come, even if its caller gave up.
    private async Task SendQueuedAsync()
    {
        uint lastId = 0;
        while (true)
        {
            await _queueChanged.WaitAsync().ConfigureAwait(false);
            PendingRequest pending;
            lock (_gate)
            {
                if (_isLost || _isDisposed)
                {
                    return;
                }

                pending = _current = _queue.Dequeue();
            }

            try
            {
                if (EndIfNotSendable(pending))
                {
                    continue;
                }

                pending.Request.Id = lastId + 1;
                var message = pending.Request.ToByteArray();
                if (pending.TryStartSending(message.Length))
                {
                    lastId++;
                    await _connection.SendAsync(message).ConfigureAwait(false);
                    await pending.Answer.Task.ConfigureAwait(false);
                }
            }
            catch (Exception e)
            {
                Lose(e);
            }
        }
    }

    // Ends a request that must not go out. True when it is over, now or before.
    private bool EndIfNotSendable(PendingRequest pending)
    {
        var status = _status;
        if (pending.CancellationToken.IsCancellationRequested)
        {
            Fail(pending, RequestOutcome.Canceled, new OperationCanceledException(pending.CancellationToken));
        }
        else if (pending.IsOverdue)
        {
            Fail(pending, RequestOutcome.Timeout, TimeoutFailure());
        }
        else if (RequestRules.IsBlocked(status, pending.Request.RequestCase) && pending.TryEnd(out _))
        {
            pending.Completion.SetException(new Sc2ClientException(
                Sc2ClientFailure.NotAllowedInStatus,
                $"{pending.Request.RequestCase} is not allowed in status {status}.",
                status));
        }

        return pending.IsEnded;
    }

    // Always receiving, so a lost connection or a message nobody asked for is seen when it happens.
    private async Task ReceiveResponsesAsync()
    {
        try
        {
            while (await _connection.ReceiveAsync().ConfigureAwait(false) is { } message)
            {
                var response = Response.Parser.ParseFrom(message.Span);
                _status = response.Status;
                PendingRequest? pending;
                lock (_gate)
                {
                    pending = _current;
                }

                if (pending is not { IsAwaitingAnswer: true } || !pending.IsAnsweredBy(response))
                {
                    break;
                }

                Complete(pending, response, message.Length);
                pending.Answer.TrySetResult();
            }

            Lose(cause: null);
        }
        catch (Exception e)
        {
            Lose(e);
        }
    }

    // Drops the connection for good and ends everything that waits.
    private void Lose(Exception? cause)
    {
        PendingRequest[] waiting;
        lock (_gate)
        {
            if (_isLost || _isDisposed)
            {
                return;
            }

            _isLost = true;
            waiting = TakeWaiting();
        }

        _connection.Dispose();
        foreach (var pending in waiting)
        {
            Fail(pending, RequestOutcome.ConnectionLost, LostFailure(cause));
        }
    }

    // Called under the lock, once the client is marked as lost or disposed.
    private PendingRequest[] TakeWaiting()
    {
        PendingRequest[] waiting = _current is null ? [.. _queue] : [_current, .. _queue];
        _queue.Clear();
        _current?.Answer.TrySetResult();

        // Wakes the sender so that it stops.
        _queueChanged.Release();
        return waiting;
    }

    // The answer to a request. Nothing happens with it when the caller no longer waits.
    private void Complete(PendingRequest pending, Response response, int size)
    {
        if (!pending.TryEnd(out _))
        {
            return;
        }

        var (failed, errors) = RequestRules.Judge(response);

        // The record is made before the caller goes on, and a throwing log function does not leave it waiting.
        try
        {
            Record(
                pending,
                failed ? RequestOutcome.RequestFailed : RequestOutcome.Success,
                new ReceivedResponse(response, size, errors));
        }
        finally
        {
            if (failed)
            {
                pending.Completion.SetException(new Sc2ClientException(
                    Sc2ClientFailure.RequestFailed,
                    $"SC2 rejected {pending.Request.RequestCase}: {string.Join("; ", errors)}",
                    response.Status,
                    errors,
                    response));
            }
            else
            {
                pending.Completion.SetResult(response);
            }
        }
    }

    // Ends a request without a response. Only the end of a sent request is recorded.
    private void Fail(PendingRequest pending, RequestOutcome outcome, Exception failure)
    {
        if (!pending.TryEnd(out var wasSent))
        {
            return;
        }

        try
        {
            if (wasSent)
            {
                failure.Data[SentMark] = true;
                Record(pending, outcome, received: null);
            }
        }
        finally
        {
            pending.Completion.SetException(failure);
        }
    }

    private void Record(PendingRequest pending, RequestOutcome outcome, ReceivedResponse? received) =>
        _log?.Invoke(RequestLog.Format(pending, outcome, _status, received, _logContent));

    private Sc2ClientException TimeoutFailure() =>
        new(Sc2ClientFailure.Timeout, "The request did not finish within its time limit.", _status);

    private Sc2ClientException LostFailure(Exception? cause) =>
        new(Sc2ClientFailure.ConnectionLost, "The connection to SC2 is lost.", _status, innerException: cause);
}
