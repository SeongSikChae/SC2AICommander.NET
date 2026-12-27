using System.Buffers;
using System.Net.WebSockets;

namespace SC2AICommander.Api;

/// <summary>
/// One WebSocket connection to SC2. It sends nothing on its own: SC2 answers an unsolicited frame with a response
/// nobody asked for.
/// </summary>
internal sealed class Sc2Connection : IDisposable
{
    private readonly ClientWebSocket _socket = new();
    private readonly ArrayBufferWriter<byte> _received = new(65536);

    public Sc2Connection()
    {
        _socket.Options.Proxy = null;
        _socket.Options.KeepAliveInterval = TimeSpan.Zero;
    }

    public Task ConnectAsync(Uri address, CancellationToken cancellationToken) =>
        _socket.ConnectAsync(address, cancellationToken);

    // Canceling a send or a receive leaves the socket unusable, so neither takes a token.
    public ValueTask SendAsync(ReadOnlyMemory<byte> message) =>
        _socket.SendAsync(message, WebSocketMessageType.Binary, endOfMessage: true, CancellationToken.None);

    /// <summary>The next whole message, valid until the next call, or null when SC2 closes.</summary>
    public async ValueTask<ReadOnlyMemory<byte>?> ReceiveAsync()
    {
        _received.ResetWrittenCount();
        ValueWebSocketReceiveResult result;
        do
        {
            result = await _socket.ReceiveAsync(_received.GetMemory(4096), CancellationToken.None)
                .ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            _received.Advance(result.Count);
        }
        while (!result.EndOfMessage);

        return _received.WrittenMemory;
    }

    // SC2 does not finish the closing handshake, so the connection is dropped without one.
    public void Dispose()
    {
        _socket.Abort();
        _socket.Dispose();
    }
}
