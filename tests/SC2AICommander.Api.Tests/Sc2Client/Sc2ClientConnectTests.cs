using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2ClientConnectTests
{
    [TestMethod]
    [Timeout(60_000)]
    [DataRow("no listener")]
    [DataRow("disconnect after ping")]
    [DataRow("ping with another id")]
    [DataRow("another kind")]
    [DataRow("unreadable bytes")]
    public async Task UnansweredConnectFailsBeforeTimeout(string server)
    {
        using var fake = new FakeApiServer();
        fake.OnPing = server switch
        {
            "disconnect after ping" => request =>
            {
                request.Connection.Close();
                return Task.CompletedTask;
            },
            "ping with another id" => AnswerWithAnotherId,
            "another kind" => request => request.Connection.SendAsync(new Response
            {
                Id = request.Id,
                Status = Status.Launched,
                AvailableMaps = new ResponseAvailableMaps(),
            }),
            _ => request => request.Connection.SendBytesAsync([0xFF, 0xFF, 0xFF, 0xFF]),
        };
        var port = server == "no listener" ? FreePort() : fake.Port;

        var clock = Stopwatch.StartNew();
        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => Sc2Client.ConnectAsync("127.0.0.1", port, new() { Timeout = TimeSpan.FromSeconds(30) }));

        Console.WriteLine($"{exception.Failure} {clock.Elapsed}");
        AssertConnectFailure(Sc2ClientFailure.ConnectFailed, exception);
        Assert.IsLessThan(TimeSpan.FromSeconds(10), clock.Elapsed);
        Assert.HasCount(server == "no listener" ? 0 : 1, fake.Connections);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("ping with another id")]
    [DataRow("timeout")]
    [DataRow("cancellation")]
    public async Task FailedConnectLeavesNoConnection(string ending)
    {
        using var server = new FakeApiServer();
        server.OnPing = ending == "ping with another id" ? AnswerWithAnotherId : _ => Task.CompletedTask;
        using var cancellation = new CancellationTokenSource();
        var limit = TimeSpan.FromSeconds(ending == "timeout" ? 2 : 30);

        var connect = server.ConnectAsync(new() { Timeout = limit }, cancellation.Token);
        if (ending == "cancellation")
        {
            await server.RequestAsync(0);
            cancellation.Cancel();
            await Assert.ThrowsAsync<OperationCanceledException>(() => connect);
        }
        else
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => connect);
            AssertConnectFailure(
                ending == "timeout" ? Sc2ClientFailure.Timeout : Sc2ClientFailure.ConnectFailed, exception);
        }

        await Assert.ContainsSingle(server.Connections).ClientEnded.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task ErrorAnswerToPingFailsConnect()
    {
        using var server = new FakeApiServer();
        server.OnPing = request => request.Connection.SendAsync(
            new Response { Id = request.Id, Status = Status.Launched, Error = { "refused" } });

        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => server.ConnectAsync());

        AssertConnectFailure(Sc2ClientFailure.ConnectFailed, exception);
    }

    private static Task AnswerWithAnotherId(FakeRequest request)
    {
        var response = request.NewResponse();
        response.Id = request.Id + 100;
        return request.Connection.SendAsync(response);
    }

    private static void AssertConnectFailure(Sc2ClientFailure expected, Sc2ClientException exception)
    {
        Assert.AreEqual(expected, exception.Failure);
        Assert.IsNull(exception.Status);
        Assert.IsNull(exception.Response);
        Assert.IsEmpty(exception.Errors);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
