using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;

namespace SC2AICommander.Api.Tests;

/// <summary>
/// Runs alone: a <see cref="ClientWebSocket"/> left at its defaults keeps the default proxy of the first such
/// connection of the process.
/// </summary>
[TestClass]
[DoNotParallelize]
public class Sc2ClientProxyTests
{
    [TestMethod]
    [Timeout(60_000)]
    public async Task ConnectsDirectlyWhenAProxyIsSet()
    {
        using var server = new FakeApiServer();
        using var proxyListener = new TcpListener(IPAddress.Loopback, 0);
        proxyListener.Start();
        var proxyConnections = 0;
        var accepting = AcceptAsync();

        var proxy = new SwitchableProxy(
            new Uri($"http://127.0.0.1:{((IPEndPoint)proxyListener.LocalEndpoint).Port}"));
        var previousHttp = HttpClient.DefaultProxy;
        var previousWeb = WebRequest.DefaultWebProxy;
        HttpClient.DefaultProxy = proxy;
        WebRequest.DefaultWebProxy = proxy;
        try
        {
            using (var control = new ClientWebSocket())
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                try
                {
                    await control.ConnectAsync(new Uri($"ws://127.0.0.1:{server.Port}/sc2api"), limit.Token);
                }
                catch (Exception e) when (e is WebSocketException or OperationCanceledException)
                {
                }
            }

            var before = Volatile.Read(ref proxyConnections);
            if (before == 0)
            {
                Assert.Inconclusive("A default connection did not use the proxy. Run this class alone.");
            }

            using var client = await server.ConnectAsync(new() { Timeout = TimeSpan.FromSeconds(10) });

            Assert.AreEqual("GET /sc2api HTTP/1.1", server.RequestLine);
            Assert.AreEqual(before, Volatile.Read(ref proxyConnections));
        }
        finally
        {
            proxy.Bypass = true;
            HttpClient.DefaultProxy = previousHttp;
            WebRequest.DefaultWebProxy = previousWeb;
            proxyListener.Stop();
            await accepting;
        }

        async Task AcceptAsync()
        {
            while (true)
            {
                try
                {
                    using var accepted = await proxyListener.AcceptTcpClientAsync();
                    Interlocked.Increment(ref proxyConnections);
                }
                catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException)
                {
                    return;
                }
            }
        }
    }

    private sealed class SwitchableProxy(Uri address) : IWebProxy
    {
        public bool Bypass { get; set; }

        public ICredentials? Credentials { get; set; }

        public Uri GetProxy(Uri destination) => address;

        public bool IsBypassed(Uri host) => Bypass;
    }
}
