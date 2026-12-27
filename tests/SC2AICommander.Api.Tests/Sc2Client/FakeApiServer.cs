using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

/// <summary>
/// A WebSocket server on <c>127.0.0.1</c> in place of SC2. It records what clients send, and the test says what
/// is answered and when. It never sends a PING.
/// </summary>
internal sealed class FakeApiServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly Lock _gate = new();
    private readonly List<FakeConnection> _connections = [];
    private readonly List<FakeRequest> _requests = [];
    private readonly List<(int Opcode, int Length)> _frames = [];
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private string? _requestLine;

    public FakeApiServer(Status status = Status.Launched)
    {
        Status = status;
        _listener.Start();
        _ = AcceptAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    /// <summary>The status of every response the test gives no other one.</summary>
    public Status Status { get; set; }

    /// <summary>How long the handshake is held back, or null to never answer it.</summary>
    public TimeSpan? HandshakeDelay { get; init; } = TimeSpan.Zero;

    /// <summary>Handles the first request of a connection, the ping a client connects with.</summary>
    public Func<FakeRequest, Task> OnPing { get; set; } = request => request.AnswerAsync();

    /// <summary>Handles every later request.</summary>
    public Func<FakeRequest, Task> OnRequest { get; set; } = request => request.AnswerAsync();

    public IReadOnlyList<FakeConnection> Connections
    {
        get
        {
            lock (_gate)
            {
                return [.. _connections];
            }
        }
    }

    /// <summary>The requests of all connections, in the order they arrived.</summary>
    public IReadOnlyList<FakeRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    /// <summary>Every frame the clients sent.</summary>
    public IReadOnlyList<(int Opcode, int Length)> Frames
    {
        get
        {
            lock (_gate)
            {
                return [.. _frames];
            }
        }
    }

    public string? RequestLine
    {
        get
        {
            lock (_gate)
            {
                return _requestLine;
            }
        }
    }

    public Task<Sc2Client> ConnectAsync(
        Sc2ClientOptions? options = null, CancellationToken cancellationToken = default) =>
        Sc2Client.ConnectAsync("127.0.0.1", Port, options, cancellationToken);

    /// <summary>The request that arrived at the given place, waiting for it when it is not there yet.</summary>
    public async Task<FakeRequest> RequestAsync(int index)
    {
        while (true)
        {
            Task changed;
            lock (_gate)
            {
                if (_requests.Count > index)
                {
                    return _requests[index];
                }

                changed = _changed.Task;
            }

            await changed.WaitAsync(TimeSpan.FromSeconds(30));
        }
    }

    public void Dispose()
    {
        _listener.Stop();
        foreach (var connection in Connections)
        {
            connection.Close();
        }
    }

    /// <summary>A response to the request: its id, the same kind with nothing in it, and the status.</summary>
    public static Response ResponseTo(Request request, Status status)
    {
        var response = new Response { Id = request.Id, Status = status };
        if (request.RequestCase != Request.RequestOneofCase.None)
        {
            var field = Response.Descriptor.FindFieldByNumber((int)request.RequestCase);
            field.Accessor.SetValue(response, NewMessage(field));
        }

        return response;
    }

    public static IMessage NewMessage(FieldDescriptor field) =>
        (IMessage)Activator.CreateInstance(field.MessageType.ClrType)!;

    private async Task AcceptAsync()
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync();
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            client.NoDelay = true;
            var connection = new FakeConnection(client);
            lock (_gate)
            {
                _connections.Add(connection);
            }

            _ = ServeAsync(connection);
        }
    }

    private async Task ServeAsync(FakeConnection connection)
    {
        try
        {
            await HandshakeAsync(connection);
            await ReadFramesAsync(connection);
        }
        catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException)
        {
        }

        connection.Ended();
    }

    private async Task HandshakeAsync(FakeConnection connection)
    {
        var header = new StringBuilder();
        var one = new byte[1];
        while (!header.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            await connection.Stream.ReadExactlyAsync(one);
            header.Append((char)one[0]);
        }

        var lines = header.ToString().Split("\r\n");
        lock (_gate)
        {
            _requestLine = lines[0];
        }

        if (HandshakeDelay is not { } delay)
        {
            while (await connection.Stream.ReadAsync(one) > 0)
            {
            }

            throw new EndOfStreamException();
        }

        await Task.Delay(delay);
        const string KeyHeader = "Sec-WebSocket-Key:";
        var key = lines.Single(line => line.StartsWith(KeyHeader, StringComparison.OrdinalIgnoreCase))
            [KeyHeader.Length..].Trim();
        var accept = Convert.ToBase64String(
            SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        await connection.Stream.WriteAsync(Encoding.ASCII.GetBytes(
            "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
            + $"Sec-WebSocket-Accept: {accept}\r\n\r\n"));
    }

    private async Task ReadFramesAsync(FakeConnection connection)
    {
        var stream = connection.Stream;
        using var message = new MemoryStream();
        var first = true;
        while (true)
        {
            var head = new byte[2];
            await stream.ReadExactlyAsync(head);
            var final = (head[0] & 0x80) != 0;
            var opcode = head[0] & 0x0F;
            var length = (long)(head[1] & 0x7F);
            if (length == 126)
            {
                var extended = new byte[2];
                await stream.ReadExactlyAsync(extended);
                length = BinaryPrimitives.ReadUInt16BigEndian(extended);
            }
            else if (length == 127)
            {
                var extended = new byte[8];
                await stream.ReadExactlyAsync(extended);
                length = BinaryPrimitives.ReadInt64BigEndian(extended);
            }

            var mask = new byte[4];
            await stream.ReadExactlyAsync(mask);
            var payload = new byte[length];
            await stream.ReadExactlyAsync(payload);
            for (var i = 0; i < payload.Length; i++)
            {
                payload[i] ^= mask[i % 4];
            }

            lock (_gate)
            {
                _frames.Add((opcode, payload.Length));
            }

            // Control frames are only recorded.
            if (opcode >= 8)
            {
                continue;
            }

            message.Write(payload);
            if (!final)
            {
                continue;
            }

            var request = new FakeRequest(
                this, connection, Request.Parser.ParseFrom(message.ToArray()), (int)message.Length);
            message.SetLength(0);
            lock (_gate)
            {
                _requests.Add(request);
                _changed.SetResult();
                _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }

            // Not awaited, so that what arrives while an answer is held back is seen when it arrives.
            _ = (first ? OnPing : OnRequest)(request);
            first = false;
        }
    }
}

/// <summary>A request a <see cref="FakeApiServer"/> received.</summary>
internal sealed class FakeRequest(FakeApiServer server, FakeConnection connection, Request message, int length)
{
    public Request Message { get; } = message;

    /// <summary>The length of the received message.</summary>
    public int Length { get; } = length;

    public FakeConnection Connection { get; } = connection;

    public uint Id => Message.Id;

    public Response NewResponse(Status? status = null) =>
        FakeApiServer.ResponseTo(Message, status ?? server.Status);

    public Task AnswerAsync() => Connection.SendAsync(NewResponse());
}

/// <summary>One accepted connection of a <see cref="FakeApiServer"/>.</summary>
internal sealed class FakeConnection(TcpClient client)
{
    private readonly SemaphoreSlim _writing = new(1);
    private readonly TaskCompletionSource _clientEnded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _closedHere;

    public NetworkStream Stream { get; } = client.GetStream();

    /// <summary>Done when the client's side of the connection ended while this side had it open.</summary>
    public Task ClientEnded => _clientEnded.Task;

    public Task SendAsync(Response response) => SendBytesAsync(response.ToByteArray());

    /// <summary>Sends the bytes as one binary message.</summary>
    public Task SendBytesAsync(byte[] data) => WriteFrameAsync(2, final: true, data);

    /// <summary>Sends the bytes in fragments of the given sizes, then an empty last fragment.</summary>
    public async Task SendFragmentedAsync(byte[] data, IEnumerable<int> sizes)
    {
        var sent = 0;
        foreach (var size in sizes)
        {
            var taken = Math.Min(size, data.Length - sent);
            await WriteFrameAsync(sent == 0 ? 2 : 0, final: false, data.AsMemory(sent, taken));
            sent += taken;
            if (sent == data.Length)
            {
                break;
            }
        }

        Assert.AreEqual(data.Length, sent, "The sizes do not cover the data.");
        await WriteFrameAsync(0, final: true, ReadOnlyMemory<byte>.Empty);
    }

    /// <summary>Closes the TCP connection without a closing handshake.</summary>
    public void Close()
    {
        _closedHere = true;
        client.Dispose();
    }

    public void Ended()
    {
        if (!_closedHere)
        {
            _clientEnded.TrySetResult();
        }
    }

    private async Task WriteFrameAsync(int opcode, bool final, ReadOnlyMemory<byte> payload)
    {
        var header = payload.Length < 126 ? 2 : payload.Length <= ushort.MaxValue ? 4 : 10;
        var frame = new byte[header + payload.Length];
        frame[0] = (byte)((final ? 0x80 : 0) | opcode);
        if (header == 2)
        {
            frame[1] = (byte)payload.Length;
        }
        else if (header == 4)
        {
            frame[1] = 126;
            BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(2), (ushort)payload.Length);
        }
        else
        {
            frame[1] = 127;
            BinaryPrimitives.WriteInt64BigEndian(frame.AsSpan(2), payload.Length);
        }

        payload.CopyTo(frame.AsMemory(header));
        await _writing.WaitAsync();
        try
        {
            await Stream.WriteAsync(frame);
        }
        finally
        {
            _writing.Release();
        }
    }
}
