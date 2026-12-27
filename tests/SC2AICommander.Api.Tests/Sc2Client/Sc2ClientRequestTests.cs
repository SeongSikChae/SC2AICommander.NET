using System.Collections.Concurrent;
using System.Security.Cryptography;
using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2ClientRequestTests
{
    [TestMethod]
    [Timeout(60_000)]
    public async Task ResultsMatchTheirRequests()
    {
        var sent = new ConcurrentDictionary<uint, Response>();
        using var server = new FakeApiServer(Status.InGame);
        server.OnRequest = request =>
        {
            var response = request.NewResponse();
            switch (request.Message.RequestCase)
            {
                case Request.RequestOneofCase.Step:
                    response.Step.SimulationLoop = request.Message.Step.Count;
                    break;
                case Request.RequestOneofCase.Observation:
                    response.Observation.Observation =
                        new Observation { GameLoop = request.Message.Observation.GameLoop };
                    break;
                default:
                    response.ReplayInfo.MapName = request.Message.ReplayInfo.ReplayPath;
                    break;
            }

            sent[request.Id] = response;
            return request.Connection.SendAsync(response);
        };
        using var client = await server.ConnectAsync();

        var results = new List<(uint Marker, Response Result)>();
        for (uint i = 0; i < 20; i++)
        {
            results.Add((i, await client.SendAsync(Marked(i))));
        }

        var overlapping = Enumerable.Range(20, 20).Select(i => (uint)i)
            .Select(marker => (Marker: marker, Task: client.SendAsync(Marked(marker))))
            .ToList();
        foreach (var (marker, task) in overlapping)
        {
            results.Add((marker, await task));
        }

        Assert.HasCount(41, server.Requests.Select(request => request.Id).Distinct().ToList());
        foreach (var (marker, result) in results)
        {
            Assert.AreEqual(sent[result.Id], result);
            Assert.AreEqual(marker, MarkerOf(result));
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false, DisplayName = "no id")]
    [DataRow(true, DisplayName = "id 12345")]
    public async Task CallerRequestIsNotChanged(bool withId)
    {
        using var server = new FakeApiServer();
        server.OnRequest = _ => Task.CompletedTask;
        using var client = await server.ConnectAsync();
        var request = new Request { Ping = new RequestPing() };
        if (withId)
        {
            request.Id = 12345;
        }

        var before = request.Clone();
        var first = client.SendAsync(request);
        var second = client.SendAsync(request);

        var firstReceived = await server.RequestAsync(1);
        Assert.AreEqual(before, request);
        Assert.AreEqual(withId, request.HasId);
        await firstReceived.AnswerAsync();
        var secondReceived = await server.RequestAsync(2);
        await secondReceived.AnswerAsync();
        var firstResult = await first;
        var secondResult = await second;

        Assert.AreEqual(before, request);
        Assert.AreEqual(withId, request.HasId);
        Assert.AreNotEqual(firstReceived.Id, secondReceived.Id);
        Assert.AreEqual(firstReceived.Id, firstResult.Id);
        Assert.AreEqual(secondReceived.Id, secondResult.Id);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task QueuedRequestsAreSentOneAtATimeInCallOrder()
    {
        var overlapped = new ConcurrentQueue<uint>();
        using var server = new FakeApiServer(Status.InGame);
        server.OnRequest = async request =>
        {
            await Task.Delay(200);
            if (server.Requests[^1] != request)
            {
                overlapped.Enqueue(request.Id);
            }

            await request.AnswerAsync();
        };
        using var client = await server.ConnectAsync();

        var calls = new Task<Response>[10];
        for (var i = 0; i < calls.Length; i++)
        {
            var marker = i;
            var caller = new Thread(() => calls[marker] = client.SendAsync(Step((uint)marker)));
            caller.Start();
            caller.Join();
        }

        await Task.WhenAll(calls);

        Assert.IsEmpty(overlapped);
        CollectionAssert.AreEqual(
            Enumerable.Range(0, 10).Select(i => (uint)i).ToList(),
            server.Requests.Skip(1).Select(request => request.Message.Step.Count).ToList());
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false, DisplayName = "first request times out")]
    [DataRow(true, DisplayName = "first request is canceled")]
    public async Task NextRequestWaitsForTheLateAnswer(bool cancel)
    {
        using var server = new FakeApiServer(Status.InGame);
        server.OnRequest = _ => Task.CompletedTask;
        using var client = await server.ConnectAsync();
        using var cancellation = new CancellationTokenSource();

        var first = client.SendAsync(Step(1), cancel ? null : TimeSpan.FromSeconds(1), cancellation.Token);
        var firstReceived = await server.RequestAsync(1);
        var second = client.SendAsync(Step(2));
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

        await Task.Delay(500);
        Assert.HasCount(2, server.Requests);
        await firstReceived.AnswerAsync();
        var secondReceived = await server.RequestAsync(2);
        Assert.AreEqual(2u, secondReceived.Message.Step.Count);
        await secondReceived.AnswerAsync();
        Assert.AreEqual(secondReceived.Id, (await second).Id);
    }

    [TestMethod]
    [Timeout(120_000)]
    public async Task LargeFragmentedResponseIsReturnedWhole()
    {
        Response? sent = null;
        using var server = new FakeApiServer(Status.InGame);
        server.OnRequest = request =>
        {
            sent = request.NewResponse();
            sent.SaveReplay.Data = ByteString.CopyFrom(RandomNumberGenerator.GetBytes(32 * 1024 * 1024));
            var sizes = new[] { 1, 1, 125, 126, 65535 }.Concat(Enumerable.Repeat(65536, 1024));
            return request.Connection.SendFragmentedAsync(sent.ToByteArray(), sizes);
        };
        using var client = await server.ConnectAsync();

        var result = await client.SendAsync(new Request { SaveReplay = new RequestSaveReplay() });

        Assert.IsTrue(result.Equals(sent));
    }

    private static Request Step(uint count) => new() { Step = new RequestStep { Count = count } };

    private static Request Marked(uint marker) => (marker % 3) switch
    {
        0 => Step(marker),
        1 => new Request { Observation = new RequestObservation { GameLoop = marker } },
        _ => new Request { ReplayInfo = new RequestReplayInfo { ReplayPath = $"{marker}" } },
    };

    private static uint MarkerOf(Response response) => response.ResponseCase switch
    {
        Response.ResponseOneofCase.Step => response.Step.SimulationLoop,
        Response.ResponseOneofCase.Observation => response.Observation.Observation.GameLoop,
        _ => uint.Parse(response.ReplayInfo.MapName),
    };
}
