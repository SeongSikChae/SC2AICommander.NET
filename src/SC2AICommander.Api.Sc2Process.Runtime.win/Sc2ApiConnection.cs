using System.Net.WebSockets;
using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api;

/// <summary>A short lived API connection, used to see that SC2 is ready and to tell it to quit.</summary>
internal sealed class Sc2ApiConnection : IDisposable
{
    private readonly ClientWebSocket _socket;

    private Sc2ApiConnection(ClientWebSocket socket) => _socket = socket;

    /// <summary>Sends a ping on a new connection and closes it. True when SC2 answered the ping.</summary>
    public static async Task<bool> PingAsync(int port, CancellationToken cancellationToken)
    {
        var response = await SendOnceAsync(port, new Request { Ping = new RequestPing() }, cancellationToken)
            .ConfigureAwait(false);
        return response.ResponseCase == Response.ResponseOneofCase.Ping;
    }

    /// <summary>Sends quit on a new connection. True when SC2 answered the quit.</summary>
    public static async Task<bool> QuitAsync(int port, CancellationToken cancellationToken)
    {
        var response = await SendOnceAsync(port, new Request { Quit = new RequestQuit() }, cancellationToken)
            .ConfigureAwait(false);
        return response.ResponseCase == Response.ResponseOneofCase.Quit;
    }

    /// <summary>True for the errors a connection attempt fails with while SC2 cannot be talked to.</summary>
    public static bool IsConnectionFailure(Exception exception) =>
        exception is WebSocketException or IOException or OperationCanceledException or InvalidProtocolBufferException;

    public void Dispose() => _socket.Dispose();

    private static async Task<Response> SendOnceAsync(int port, Request request, CancellationToken cancellationToken)
    {
        using var connection = await ConnectAsync(port, cancellationToken).ConfigureAwait(false);
        var response = await connection.RequestAsync(request, cancellationToken).ConfigureAwait(false);
        await connection.CloseOutputAsync(cancellationToken).ConfigureAwait(false);
        return response;
    }

    private static async Task<Sc2ApiConnection> ConnectAsync(int port, CancellationToken cancellationToken)
    {
        var socket = new ClientWebSocket();
        try
        {
            socket.Options.Proxy = null;
            await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/sc2api"), cancellationToken)
                .ConfigureAwait(false);
            return new Sc2ApiConnection(socket);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private async Task<Response> RequestAsync(Request request, CancellationToken cancellationToken)
    {
        await _socket
            .SendAsync(request.ToByteArray(), WebSocketMessageType.Binary, endOfMessage: true, cancellationToken)
            .ConfigureAwait(false);

        using var message = new MemoryStream();
        var buffer = new byte[4096];
        ValueWebSocketReceiveResult received;
        do
        {
            received = await _socket.ReceiveAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            if (received.MessageType == WebSocketMessageType.Close)
            {
                throw new WebSocketException(WebSocketError.ConnectionClosedPrematurely);
            }

            message.Write(buffer, 0, received.Count);
        }
        while (!received.EndOfMessage);

        return Response.Parser.ParseFrom(message.GetBuffer(), 0, (int)message.Length);
    }

    // The answer is already here, so a failing close does not change the result.
    private async Task CloseOutputAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, statusDescription: null, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
        }
    }
}
