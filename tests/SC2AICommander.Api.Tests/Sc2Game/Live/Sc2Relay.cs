using System.Net.WebSockets;
using Google.Protobuf;
using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;

namespace SC2AICommander.Api.Tests;

/// <summary>
/// A <see cref="FakeApiServer"/> in front of one real SC2. It passes requests and answers on unchanged, and a test
/// can have it hold one back or drop the client at one. It makes up no answer: the game is the one in SC2.
/// </summary>
internal sealed class Sc2Relay : IDisposable
{
    private readonly FakeApiServer _server = new();

    // Not a LiveConnection: its socket sends frames on its own, and SC2 answers them with responses nobody asked for.
    private readonly Sc2Connection _sc2 = new();

    // One request and its answer at a time on the connection to SC2.
    private readonly SemaphoreSlim _exchange = new(1);

    private readonly Lock _gate = new();
    private readonly List<RelayHold> _waiting = [];
    private readonly List<RelayHold> _taken = [];

    private Sc2Relay()
    {
        _server.OnPing = PassOnAsync;
        _server.OnRequest = PassOnAsync;
    }

    public int Port => _server.Port;

    public static async Task<Sc2Relay> StartAsync(int sc2Port)
    {
        var relay = new Sc2Relay();
        await relay._sc2.ConnectAsync(new Uri($"ws://127.0.0.1:{sc2Port}/sc2api"), CancellationToken.None);
        return relay;
    }

    /// <summary>How many requests of the kind have arrived from the client.</summary>
    public int Count(RequestCase kind) => _server.Requests.Count(request => request.Message.RequestCase == kind);

    /// <summary>Keeps the next request of the kind from SC2 until it is released.</summary>
    public RelayHold HoldRequest(RequestCase kind) => Add(kind, RelayAction.HoldRequest);

    /// <summary>Sends the next request of the kind to SC2 and keeps the answer until it is released.</summary>
    public RelayHold HoldAnswer(RequestCase kind) => Add(kind, RelayAction.HoldAnswer);

    /// <summary>Closes the connection of the client when its next request of the kind arrives.</summary>
    public RelayHold DropAt(RequestCase kind) => Add(kind, RelayAction.Drop);

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var hold in _taken)
            {
                hold.Abandon();
            }
        }

        _server.Dispose();
        _sc2.Dispose();
    }

    private RelayHold Add(RequestCase kind, RelayAction action)
    {
        var hold = new RelayHold(kind, action);
        lock (_gate)
        {
            _waiting.Add(hold);
        }

        return hold;
    }

    private RelayHold? Take(RequestCase kind)
    {
        lock (_gate)
        {
            var hold = _waiting.Find(waiting => waiting.Kind == kind);
            if (hold is not null)
            {
                _waiting.Remove(hold);
                _taken.Add(hold);
            }

            return hold;
        }
    }

    private async Task PassOnAsync(FakeRequest request)
    {
        var hold = Take(request.Message.RequestCase);
        hold?.Arrive();
        if (hold is { Action: RelayAction.Drop })
        {
            request.Connection.Close();
            return;
        }

        try
        {
            if (hold is { Action: RelayAction.HoldRequest })
            {
                await hold.Released;
            }

            var answer = await ExchangeAsync(request.Message);
            if (hold is { Action: RelayAction.HoldAnswer })
            {
                await hold.Released;
            }

            await request.Connection.SendBytesAsync(answer);
        }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException
            or OperationCanceledException)
        {
            // One of the two sides is gone, so the other one has nothing to wait for.
            request.Connection.Close();
        }
    }

    private async Task<byte[]> ExchangeAsync(Request request)
    {
        await _exchange.WaitAsync();
        try
        {
            await _sc2.SendAsync(request.ToByteArray());
            var answer = await _sc2.ReceiveAsync() ?? throw new IOException("SC2 closed the connection.");
            return answer.ToArray();
        }
        finally
        {
            _exchange.Release();
        }
    }
}

internal enum RelayAction
{
    HoldRequest,
    HoldAnswer,
    Drop,
}

/// <summary>What an <see cref="Sc2Relay"/> does with one request.</summary>
internal sealed class RelayHold(RequestCase kind, RelayAction action)
{
    private readonly TaskCompletionSource _arrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public RequestCase Kind { get; } = kind;

    public RelayAction Action { get; } = action;

    /// <summary>Done when the request has arrived at the relay. Fails when it does not within a minute.</summary>
    public Task Arrived => _arrived.Task.WaitAsync(TimeSpan.FromMinutes(1));

    public Task Released => _released.Task;

    public void Arrive() => _arrived.TrySetResult();

    public void Release() => _released.TrySetResult();

    public void Abandon() => _released.TrySetCanceled();
}
