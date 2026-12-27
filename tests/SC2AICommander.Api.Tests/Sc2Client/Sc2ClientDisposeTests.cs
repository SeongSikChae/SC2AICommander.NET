using System.Diagnostics;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2ClientDisposeTests
{
    [TestMethod]
    [Timeout(60_000)]
    public async Task DisposeEndsWaitingRequests()
    {
        using var server = new FakeApiServer();
        server.OnRequest = _ => Task.CompletedTask;
        using var client = await server.ConnectAsync();
        var sent = client.SendAsync(Ping());
        var queued = client.SendAsync(Ping());
        var received = await server.RequestAsync(1);

        var clock = Stopwatch.StartNew();
        client.Dispose();
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => sent);
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => queued);

        Assert.IsLessThan(TimeSpan.FromSeconds(1), clock.Elapsed);
        await received.Connection.ClientEnded.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false, DisplayName = "connected client")]
    [DataRow(true, DisplayName = "lost client")]
    public async Task DisposedClientRejectsRequests(bool lostFirst)
    {
        using var server = new FakeApiServer();
        using var client = await server.ConnectAsync();
        if (lostFirst)
        {
            Assert.ContainsSingle(server.Connections).Close();
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => client.SendAsync(Ping()));
            Assert.AreEqual(Sc2ClientFailure.ConnectionLost, exception.Failure);
        }

        client.Dispose();
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => client.SendAsync(Ping()));
        client.Dispose();

        Assert.AreEqual(Status.Launched, client.Status);
    }

    private static Request Ping() => new() { Ping = new RequestPing() };
}
