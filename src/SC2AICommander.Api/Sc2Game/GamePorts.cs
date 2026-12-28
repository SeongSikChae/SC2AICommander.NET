using System.Net;
using System.Net.Sockets;
using SC2APIProtocol;

namespace SC2AICommander.Api;

/// <summary>
/// The four ports the two sides of one bot match join with. No other game of this program gets one of them until
/// this is disposed.
/// </summary>
internal sealed class GamePorts : IDisposable
{
    private const int Count = 4;

    // The ports every game of this program holds. Read and changed only under the lock.
    private static readonly Lock Gate = new();
    private static readonly HashSet<int> Taken = [];

    private readonly int[] _ports;
    private bool _isDisposed;

    private GamePorts(int[] ports) => _ports = ports;

    public PortSet ServerPorts => new() { GamePort = _ports[0], BasePort = _ports[1] };

    public PortSet ClientPorts => new() { GamePort = _ports[2], BasePort = _ports[3] };

    public static GamePorts Reserve() => Reserve(PortFromSystem);

    /// <summary>
    /// Takes the first four candidates that no game holds and that are free on <c>127.0.0.1</c>, both for TCP and
    /// for UDP.
    /// </summary>
    /// <param name="nextCandidate">Gives one port after another to try.</param>
    public static GamePorts Reserve(Func<int> nextCandidate)
    {
        var ports = new List<int>(Count);
        try
        {
            while (ports.Count < Count)
            {
                var port = nextCandidate();
                lock (Gate)
                {
                    if (!Taken.Contains(port)
                        && IsFree(port, SocketType.Stream, ProtocolType.Tcp)
                        && IsFree(port, SocketType.Dgram, ProtocolType.Udp))
                    {
                        Taken.Add(port);
                        ports.Add(port);
                    }
                }
            }
        }
        catch
        {
            Release(ports);
            throw;
        }

        return new GamePorts([.. ports]);
    }

    public void Dispose()
    {
        if (!_isDisposed)
        {
            _isDisposed = true;
            Release(_ports);
        }
    }

    private static void Release(IEnumerable<int> ports)
    {
        lock (Gate)
        {
            Taken.ExceptWith(ports);
        }
    }

    // A port the system has free for TCP. Whether it serves is found by trying it.
    private static int PortFromSystem()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)socket.LocalEndPoint!).Port;
    }

    private static bool IsFree(int port, SocketType type, ProtocolType protocol)
    {
        using var socket = new Socket(AddressFamily.InterNetwork, type, protocol);
        try
        {
            socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
