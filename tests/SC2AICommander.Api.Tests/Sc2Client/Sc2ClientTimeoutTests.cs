using System.Diagnostics;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2ClientTimeoutTests
{
    [TestMethod]
    [Timeout(60_000)]
    [DataRow(1, 2, DisplayName = "(1) no handshake")]
    [DataRow(2, 2, DisplayName = "(2) late handshake and no ping answer")]
    [DataRow(3, 2, DisplayName = "(3) client limit")]
    [DataRow(4, 1, DisplayName = "(4) shorter request limit")]
    [DataRow(5, 4, DisplayName = "(5) longer request limit")]
    [DataRow(6, 2, DisplayName = "(6) limit covers the queue and the answer")]
    [DataRow(7, 1, DisplayName = "(7) limit passes in the queue")]
    public async Task SilentServerEndsWithTimeoutAtTheLimit(int row, int expectedSeconds)
    {
        using var server = new FakeApiServer
        {
            HandshakeDelay = row switch
            {
                1 => null,
                2 => TimeSpan.FromSeconds(1.5),
                _ => TimeSpan.Zero,
            },
        };
        if (row == 2)
        {
            server.OnPing = _ => Task.CompletedTask;
        }

        server.OnRequest = _ => Task.CompletedTask;
        var clientLimit = TimeSpan.FromSeconds(row switch { 4 => 5, 5 => 1, _ => 2 });

        Sc2ClientException exception;
        TimeSpan elapsed;
        if (row <= 2)
        {
            var clock = Stopwatch.StartNew();
            exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
                () => server.ConnectAsync(new() { Timeout = clientLimit }));
            elapsed = clock.Elapsed;
        }
        else
        {
            using var client = await server.ConnectAsync(new() { Timeout = clientLimit });
            var first = row >= 6 ? client.SendAsync(Ping(), Timeout.InfiniteTimeSpan) : null;
            TimeSpan? limit = row switch
            {
                4 => TimeSpan.FromSeconds(1),
                5 => TimeSpan.FromSeconds(4),
                6 => TimeSpan.FromSeconds(2),
                7 => TimeSpan.FromSeconds(1),
                _ => null,
            };

            var clock = Stopwatch.StartNew();
            var call = client.SendAsync(Ping(), limit);
            if (row == 6)
            {
                var received = await server.RequestAsync(1);
                await Task.Delay(TimeSpan.FromSeconds(1.5) - clock.Elapsed);
                await received.AnswerAsync();
                await first!;
            }

            exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => call);
            elapsed = clock.Elapsed;

            if (row == 7)
            {
                Assert.HasCount(2, server.Requests);
            }
        }

        Console.WriteLine($"{exception.Failure} {elapsed}");
        Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(expectedSeconds), elapsed);
        Assert.IsLessThan(TimeSpan.FromSeconds(expectedSeconds + 1), elapsed);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(true, 0)]
    [DataRow(true, -2)]
    [DataRow(true, -1000)]
    [DataRow(false, 0)]
    [DataRow(false, -2)]
    [DataRow(false, -1000)]
    public async Task NonPositiveTimeoutIsRejectedWithoutSending(bool onConnect, int milliseconds)
    {
        using var server = new FakeApiServer();
        var limit = TimeSpan.FromMilliseconds(milliseconds);
        if (onConnect)
        {
            await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
                () => server.ConnectAsync(new() { Timeout = limit }));
            await Task.Delay(500);
            Assert.IsEmpty(server.Connections);
            return;
        }

        using var client = await server.ConnectAsync();
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() => client.SendAsync(Step(1), limit));
        await client.SendAsync(Ping());

        CollectionAssert.AreEqual(
            new[] { Request.RequestOneofCase.Ping, Request.RequestOneofCase.Ping },
            server.Requests.Select(request => request.Message.RequestCase).ToArray());
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task InfiniteRequestTimeoutOutlivesClientTimeout()
    {
        using var server = new FakeApiServer();
        server.OnRequest = async request =>
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
            await request.AnswerAsync();
        };
        using var client = await server.ConnectAsync(new() { Timeout = TimeSpan.FromSeconds(1) });

        var result = await client.SendAsync(Ping(), Timeout.InfiniteTimeSpan);

        Assert.AreEqual(Response.ResponseOneofCase.Ping, result.ResponseCase);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task HugeTimeoutIsAccepted()
    {
        using var server = new FakeApiServer();
        server.OnRequest = async request =>
        {
            await Task.Delay(200);
            await request.AnswerAsync();
        };
        using var client = await server.ConnectAsync(new() { Timeout = TimeSpan.MaxValue });

        var result = await client.SendAsync(Ping(), TimeSpan.MaxValue);

        Assert.AreEqual(Response.ResponseOneofCase.Ping, result.ResponseCase);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("connect ping")]
    [DataRow("answer")]
    [DataRow("turn")]
    public async Task CancellationEndsTheWait(string waitingFor)
    {
        using var server = new FakeApiServer();
        if (waitingFor == "connect ping")
        {
            server.OnPing = _ => Task.CompletedTask;
        }

        server.OnRequest = _ => Task.CompletedTask;
        var options = new Sc2ClientOptions { Timeout = TimeSpan.FromSeconds(30) };
        using var cancellation = new CancellationTokenSource();
        using var client = waitingFor == "connect ping" ? null : await server.ConnectAsync(options);

        Task call;
        switch (waitingFor)
        {
            case "connect ping":
                call = server.ConnectAsync(options, cancellation.Token);
                await server.RequestAsync(0);
                break;
            case "answer":
                call = client!.SendAsync(Ping(), cancellationToken: cancellation.Token);
                await server.RequestAsync(1);
                break;
            default:
                _ = client!.SendAsync(Ping());
                call = client.SendAsync(Ping(), cancellationToken: cancellation.Token);
                await server.RequestAsync(1);
                await Task.Delay(500);
                break;
        }

        var clock = Stopwatch.StartNew();
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => call);

        Assert.IsLessThan(TimeSpan.FromSeconds(1), clock.Elapsed);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false, DisplayName = "first request times out")]
    [DataRow(true, DisplayName = "first request is canceled")]
    public async Task LateAnswerIsDroppedAndConnectionReused(bool cancel)
    {
        using var server = new FakeApiServer(Status.InGame);
        server.OnRequest = _ => Task.CompletedTask;
        using var client = await server.ConnectAsync();
        using var cancellation = new CancellationTokenSource();

        var first = client.SendAsync(Step(1), cancel ? null : TimeSpan.FromSeconds(1), cancellation.Token);
        var firstReceived = await server.RequestAsync(1);
        if (cancel)
        {
            cancellation.Cancel();
            await Assert.ThrowsAsync<OperationCanceledException>(() => first);
        }
        else
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => first);
            Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
        }

        await firstReceived.AnswerAsync();
        var second = client.SendAsync(Step(2));
        var secondReceived = await server.RequestAsync(2);
        var response = secondReceived.NewResponse();
        response.Step.SimulationLoop = secondReceived.Message.Step.Count;
        await secondReceived.Connection.SendAsync(response);

        Assert.AreEqual(response, await second);
        Assert.AreSame(firstReceived.Connection, secondReceived.Connection);
        Assert.HasCount(1, server.Connections);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("canceled before the call")]
    [DataRow("canceled in the queue")]
    [DataRow("timed out in the queue")]
    public async Task UnsentRequestIsNeverSent(string ending)
    {
        using var server = new FakeApiServer(Status.InGame);
        server.OnRequest = _ => Task.CompletedTask;
        using var client = await server.ConnectAsync();
        using var cancellation = new CancellationTokenSource();
        var queued = ending != "canceled before the call";
        var first = queued ? client.SendAsync(Step(1)) : null;
        if (ending == "canceled before the call")
        {
            cancellation.Cancel();
        }

        var unsent = client.SendAsync(
            Step(7), ending == "timed out in the queue" ? TimeSpan.FromSeconds(1) : null, cancellation.Token);
        if (ending == "canceled in the queue")
        {
            cancellation.Cancel();
        }

        if (ending == "timed out in the queue")
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => unsent);
            Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
        }
        else
        {
            await Assert.ThrowsAsync<OperationCanceledException>(() => unsent);
        }

        if (queued)
        {
            await (await server.RequestAsync(1)).AnswerAsync();
            await first!;
        }

        server.OnRequest = request => request.AnswerAsync();
        var last = await client.SendAsync(Step(9));

        var received = server.Requests.Skip(1).Select(request => request.Message.Step.Count).ToArray();
        CollectionAssert.AreEqual(queued ? new uint[] { 1, 9 } : new uint[] { 9 }, received);
        Assert.AreEqual(server.Requests[^1].Id, last.Id);
    }

    private static Request Ping() => new() { Ping = new RequestPing() };

    private static Request Step(uint count) => new() { Step = new RequestStep { Count = count } };
}
