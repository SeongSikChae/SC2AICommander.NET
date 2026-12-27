using System.Net;
using System.Net.Sockets;

namespace SC2AICommander.Api;

/// <summary>
/// The ports given to the SC2 instances of this program. A port stays reserved until its launch fails or its
/// stop is done, so SC2 ending on its own does not release it.
/// </summary>
internal static class Sc2PortReservations
{
    // SC2 opens this port on its own.
    private const int Sc2OwnPort = 6119;

    private static readonly Lock Gate = new();
    private static readonly HashSet<int> Reserved = [];

    /// <summary>Takes candidates until one is not reserved and not SC2's own port, and reserves it.</summary>
    public static int Reserve(Func<int> nextCandidate)
    {
        lock (Gate)
        {
            while (true)
            {
                var port = nextCandidate();
                if (port != Sc2OwnPort && Reserved.Add(port))
                {
                    return port;
                }
            }
        }
    }

    public static void Release(int port)
    {
        lock (Gate)
        {
            Reserved.Remove(port);
        }
    }

    /// <summary>A port the operating system reports as free right now.</summary>
    public static int NextFreeCandidate()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
