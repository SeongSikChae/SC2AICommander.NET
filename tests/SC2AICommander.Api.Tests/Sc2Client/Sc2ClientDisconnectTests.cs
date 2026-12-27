using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2ClientDisconnectTests
{
    [TestMethod]
    [Timeout(60_000)]
    [DataRow("another id")]
    [DataRow("another kind")]
    [DataRow("unreadable bytes")]
    [DataRow("unsolicited")]
    public async Task ForeignMessageDropsTheConnection(string message)
    {
        using var server = new FakeApiServer();
        server.OnRequest = request =>
        {
            switch (message)
            {
                case "another id":
                    var response = request.NewResponse();
                    response.Id = request.Id + 100;
                    return request.Connection.SendAsync(response);
                case "another kind":
                    return request.Connection.SendAsync(new Response
                    {
                        Id = request.Id,
                        Status = Status.Launched,
                        AvailableMaps = new ResponseAvailableMaps(),
                    });
                case "unreadable bytes":
                    return request.Connection.SendBytesAsync([0xFF, 0xFF, 0xFF, 0xFF]);
                default:
                    return request.AnswerAsync();
            }
        };
        using var client = await server.ConnectAsync(new() { Timeout = TimeSpan.FromSeconds(10) });
        if (message == "unsolicited")
        {
            var ping = await server.RequestAsync(0);
            var response = ping.NewResponse();
            response.Id = ping.Id + 1;
            await ping.Connection.SendAsync(response);
            await Task.Delay(500);
        }

        await AssertLostAsync(client);
        var received = server.Requests.Count;
        await AssertLostAsync(client);

        Assert.HasCount(received, server.Requests);
        if (message == "unsolicited")
        {
            // Only the connect ping: the connection was already dropped when the first call was made.
            Assert.HasCount(1, server.Requests);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task DroppedConnectionIsNotReopened()
    {
        using var server = new FakeApiServer();
        using var client = await server.ConnectAsync();
        Assert.ContainsSingle(server.Connections).Close();

        await AssertLostAsync(client);
        await Task.Delay(TimeSpan.FromSeconds(5));
        await AssertLostAsync(client);

        Assert.HasCount(1, server.Connections);
    }

    private static async Task AssertLostAsync(Sc2Client client)
    {
        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => client.SendAsync(new Request { Ping = new RequestPing() }));
        Assert.AreEqual(Sc2ClientFailure.ConnectionLost, exception.Failure);
        Assert.IsNull(exception.Response);
        Assert.IsEmpty(exception.Errors);
    }
}
