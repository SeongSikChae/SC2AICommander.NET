using System.Net;
using System.Net.Sockets;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class GamePortsTests
{
    [TestMethod]
    [Timeout(60_000)]
    public void PortsInUseByTcpOrUdpAreSkipped()
    {
        using var tcp = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        tcp.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        tcp.Listen();
        using var udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        udp.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var tcpOnly = ((IPEndPoint)tcp.LocalEndPoint!).Port;
        var udpOnly = ((IPEndPoint)udp.LocalEndPoint!).Port;
        var free = FreePorts(4);
        var candidates = new Queue<int>([tcpOnly, udpOnly, .. free]);

        using var ports = GamePorts.Reserve(candidates.Dequeue);

        CollectionAssert.AreEqual(free, PortsOf(ports));
    }

    [TestMethod]
    [Timeout(60_000)]
    public void ReservedPortsAreNotPickedAgain()
    {
        var free = FreePorts(8);
        var firstCandidates = new Queue<int>(free[..4]);
        var secondCandidates = new Queue<int>(free);

        using var first = GamePorts.Reserve(firstCandidates.Dequeue);
        using var second = GamePorts.Reserve(secondCandidates.Dequeue);

        CollectionAssert.AreEqual(free[4..], PortsOf(second));
    }

    /// <summary>Different ports that are free on <c>127.0.0.1</c> for TCP and for UDP.</summary>
    /// <param name="excluded">Ports not to give.</param>
    internal static int[] FreePorts(int count, IReadOnlySet<int>? excluded = null)
    {
        var held = new List<Socket>();
        var ports = new List<int>();
        try
        {
            while (ports.Count < count)
            {
                var tcp = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                held.Add(tcp);
                tcp.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                var port = ((IPEndPoint)tcp.LocalEndPoint!).Port;
                var udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                held.Add(udp);
                try
                {
                    udp.Bind(new IPEndPoint(IPAddress.Loopback, port));
                }
                catch (SocketException)
                {
                    continue;
                }

                if (excluded is null || !excluded.Contains(port))
                {
                    ports.Add(port);
                }
            }
        }
        finally
        {
            foreach (var socket in held)
            {
                socket.Dispose();
            }
        }

        return [.. ports];
    }

    internal static int[] PortsOf(GamePorts ports) =>
    [
        ports.ServerPorts.GamePort, ports.ServerPorts.BasePort,
        ports.ClientPorts.GamePort, ports.ClientPorts.BasePort,
    ];
}
