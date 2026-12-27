using System.Diagnostics;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2ClientStatusTests
{
    private static readonly string[] BlockedInLaunched =
    [
        "restart_game", "leave_game", "quick_save", "quick_load", "game_info", "observation", "step", "action",
        "obs_action", "data", "query", "save_replay", "map_command", "debug",
    ];

    private static readonly Dictionary<Status, string[]> Blocked = new()
    {
        [Status.Launched] = BlockedInLaunched,
        [Status.InitGame] = [.. BlockedInLaunched, "create_game", "start_replay"],
        [Status.InGame] = ["join_game"],
        [Status.InReplay] =
        [
            "join_game", "restart_game", "action", "debug", "map_command", "save_replay", "quick_save",
            "quick_load",
        ],
        [Status.Ended] = ["join_game", "action", "step", "map_command", "quick_save"],
        [Status.Quit] = [],
        [Status.Unknown] = [],
    };

    [TestMethod]
    [Timeout(60_000)]
    public async Task StatusFollowsFailedAndLateResponses()
    {
        using var server = new FakeApiServer(Status.InGame);
        server.OnRequest = request => request.Connection.SendAsync(
            new Response { Id = request.Id, Status = Status.Ended, Error = { "failed" } });
        using var client = await server.ConnectAsync();
        Assert.AreEqual(Status.InGame, client.Status);

        await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => client.SendAsync(new Request { GameInfo = new RequestGameInfo() }));
        Assert.AreEqual(Status.Ended, client.Status);

        server.OnRequest = _ => Task.CompletedTask;
        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => client.SendAsync(new Request { Ping = new RequestPing() }, TimeSpan.FromSeconds(1)));
        Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
        var late = server.Requests[^1];
        await late.Connection.SendAsync(late.NewResponse(Status.InReplay));
        var clock = Stopwatch.StartNew();
        while (client.Status != Status.InReplay && clock.Elapsed < TimeSpan.FromSeconds(2))
        {
            await Task.Delay(20);
        }

        Assert.AreEqual(Status.InReplay, client.Status);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(Status.Launched)]
    [DataRow(Status.InitGame)]
    [DataRow(Status.InGame)]
    [DataRow(Status.InReplay)]
    [DataRow(Status.Ended)]
    [DataRow(Status.Quit)]
    [DataRow(Status.Unknown)]
    public async Task BlockedPairsAreNotSent(Status status)
    {
        using var server = new FakeApiServer(status);
        server.OnRequest = request => request.Message.RequestCase == Request.RequestOneofCase.None
            ? request.Connection.SendAsync(
                new Response { Id = request.Id, Status = status, Error = { "Request missing command" } })
            : request.AnswerAsync();
        using var client = await server.ConnectAsync();
        var fields = Request.Descriptor.Oneofs[0].Fields;
        Assert.HasCount(22, fields);
        Assert.AreEqual(44, Blocked.Values.Sum(names => names.Length));

        var refused = 0;
        foreach (var field in fields)
        {
            var request = new Request();
            field.Accessor.SetValue(request, FakeApiServer.NewMessage(field));
            var received = server.Requests.Count;

            if (Blocked[status].Contains(field.Name))
            {
                var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
                    () => client.SendAsync(request), field.Name);
                Assert.AreEqual(Sc2ClientFailure.NotAllowedInStatus, exception.Failure, field.Name);
                Assert.AreEqual(status, exception.Status, field.Name);
                Assert.HasCount(received, server.Requests, field.Name);
                refused++;
            }
            else
            {
                await client.SendAsync(request);
                Assert.HasCount(received + 1, server.Requests, field.Name);
            }
        }

        var before = server.Requests.Count;
        var empty = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => client.SendAsync(new Request()));
        Assert.AreEqual(Sc2ClientFailure.RequestFailed, empty.Failure);
        Assert.HasCount(before + 1, server.Requests);
        Assert.AreEqual(Blocked[status].Length, refused);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(Status.Launched, false, Status.InGame, true, DisplayName = "(1) allowed by the answer")]
    [DataRow(Status.InGame, false, Status.Launched, false, DisplayName = "(2) ruled out by the answer")]
    [DataRow(Status.InGame, true, Status.Launched, false, DisplayName = "(3) ruled out by a late answer")]
    [DataRow(Status.Launched, true, Status.InGame, true, DisplayName = "(4) allowed by a late answer")]
    public async Task BlockingUsesTheStatusAtSendTime(Status connected, bool late, Status answered, bool isSent)
    {
        using var server = new FakeApiServer(connected);
        server.OnRequest = _ => Task.CompletedTask;
        using var client = await server.ConnectAsync();

        var first = client.SendAsync(
            new Request { Ping = new RequestPing() }, late ? TimeSpan.FromSeconds(1) : null);
        var firstReceived = await server.RequestAsync(1);
        var second = client.SendAsync(new Request { Step = new RequestStep() });
        if (late)
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => first);
            Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
        }

        server.Status = answered;
        await firstReceived.AnswerAsync();

        if (isSent)
        {
            var secondReceived = await server.RequestAsync(2);
            await secondReceived.AnswerAsync();
            Assert.AreEqual(secondReceived.Id, (await second).Id);
        }
        else
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => second);
            Assert.AreEqual(Sc2ClientFailure.NotAllowedInStatus, exception.Failure);
            Assert.AreEqual(Status.Launched, exception.Status);
            Assert.HasCount(2, server.Requests);
        }
    }
}
