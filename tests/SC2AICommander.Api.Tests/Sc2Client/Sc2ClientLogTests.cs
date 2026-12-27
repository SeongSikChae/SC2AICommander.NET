using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public partial class Sc2ClientLogTests
{
    [TestMethod]
    [Timeout(60_000)]
    public async Task EachSentRequestIsLoggedOnce()
    {
        var lines = new ConcurrentQueue<string>();
        var responses = new ConcurrentDictionary<FakeRequest, Response>();
        var options = new Sc2ClientOptions { Log = lines.Enqueue };
        using var server = new FakeApiServer(Status.InGame);

        Task AnswerAsync(FakeRequest request, Response? response = null)
        {
            response ??= request.NewResponse();
            responses[request] = response;
            return request.Connection.SendAsync(response);
        }

        server.OnPing = request => AnswerAsync(request);
        server.OnRequest = _ => Task.CompletedTask;
        var client = await server.ConnectAsync(options);

        // Success after 300ms.
        var call = client.SendAsync(Step());
        var received = await server.RequestAsync(1);
        await Task.Delay(300);
        await AnswerAsync(received);
        await call;

        // Rejected.
        call = client.SendAsync(AvailableMaps());
        received = await server.RequestAsync(2);
        await AnswerAsync(
            received, new Response { Id = received.Id, Status = Status.Ended, Error = { "top1", "top2" } });
        await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => call);

        // Timed out, answered late.
        call = client.SendAsync(Ping(), TimeSpan.FromSeconds(1));
        await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => call);
        received = await server.RequestAsync(3);
        await received.AnswerAsync();

        // Canceled, answered late.
        using (var cancellation = new CancellationTokenSource())
        {
            call = client.SendAsync(Ping(), cancellationToken: cancellation.Token);
            received = await server.RequestAsync(4);
            cancellation.Cancel();
            await Assert.ThrowsAsync<OperationCanceledException>(() => call);
            await received.AnswerAsync();
        }

        // One held back for a second, and one that waits for its turn.
        call = client.SendAsync(Ping());
        var next = client.SendAsync(AvailableMaps());
        received = await server.RequestAsync(5);
        await Task.Delay(TimeSpan.FromSeconds(1));
        await AnswerAsync(received);
        received = await server.RequestAsync(6);
        await Task.Delay(100);
        await AnswerAsync(received);
        await call;
        await next;

        // Never sent: ruled out by the status, timed out and canceled in the queue.
        var refused = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => client.SendAsync(new Request { JoinGame = new RequestJoinGame() }));
        Assert.AreEqual(Sc2ClientFailure.NotAllowedInStatus, refused.Failure);
        using (var cancellation = new CancellationTokenSource())
        {
            call = client.SendAsync(Ping());
            var overdue = client.SendAsync(Ping(), TimeSpan.FromMilliseconds(200));
            var canceled = client.SendAsync(Ping(), cancellationToken: cancellation.Token);
            received = await server.RequestAsync(7);
            cancellation.Cancel();
            await Assert.ThrowsAsync<OperationCanceledException>(() => canceled);
            await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => overdue);
            await AnswerAsync(received);
            await call;
        }

        // The server drops the connection.
        call = client.SendAsync(Ping());
        (await server.RequestAsync(8)).Connection.Close();
        await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => call);
        client.Dispose();

        // Disposed with one request sent and one waiting.
        var second = await server.ConnectAsync(options);
        call = second.SendAsync(Step());
        next = second.SendAsync(Step());
        await server.RequestAsync(10);
        second.Dispose();
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => call);
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => next);
        await Task.Delay(TimeSpan.FromSeconds(1));

        var expected = new (string Outcome, Status Status)[]
        {
            ("Success", Status.InGame), // connect ping
            ("Success", Status.InGame),
            ("RequestFailed", Status.Ended),
            ("Timeout", Status.Ended),
            ("Canceled", Status.InGame),
            ("Success", Status.InGame),
            ("Success", Status.InGame),
            ("Success", Status.InGame),
            ("ConnectionLost", Status.InGame),
            ("Success", Status.InGame), // connect ping of the second client
            ("Closed", Status.InGame),
        };
        var requests = server.Requests;
        var logged = lines.ToArray();
        foreach (var line in logged)
        {
            Console.WriteLine(line);
        }

        Assert.HasCount(expected.Length, requests);
        Assert.HasCount(requests.Count, logged);
        var elapsed = new double[logged.Length];
        for (var i = 0; i < logged.Length; i++)
        {
            var match = Record().Match(logged[i]);
            Assert.IsTrue(match.Success, logged[i]);
            Assert.AreEqual(requests[i].Message.RequestCase.ToString(), match.Groups["request"].Value, logged[i]);
            Assert.AreEqual($"{requests[i].Id}", match.Groups["id"].Value, logged[i]);
            Assert.AreEqual($"{requests[i].Length}", match.Groups["requestBytes"].Value, logged[i]);
            Assert.AreEqual(expected[i].Outcome, match.Groups["outcome"].Value, logged[i]);
            Assert.AreEqual(expected[i].Status.ToString(), match.Groups["status"].Value, logged[i]);
            elapsed[i] = double.Parse(match.Groups["elapsed"].Value, CultureInfo.InvariantCulture);
            if (responses.TryGetValue(requests[i], out var response))
            {
                Assert.AreEqual($"{response.CalculateSize()}", match.Groups["responseBytes"].Value, logged[i]);
                Assert.AreEqual(string.Join("; ", response.Error), match.Groups["errors"].Value, logged[i]);
            }
            else
            {
                Assert.IsFalse(match.Groups["responseBytes"].Success, logged[i]);
            }
        }

        Assert.IsGreaterThanOrEqualTo(300, elapsed[1]);
        Assert.IsLessThan(2300, elapsed[1]);
        Assert.IsLessThan(900, elapsed[6]);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(true, DisplayName = "content logged")]
    [DataRow(false, DisplayName = "content not set")]
    public async Task ContentIsLoggedOnlyWhenEnabled(bool logContent)
    {
        var lines = new ConcurrentQueue<string>();
        var responses = new ConcurrentDictionary<FakeRequest, Response>();
        using var server = new FakeApiServer();
        server.OnPing = request =>
        {
            var response = request.NewResponse();
            response.Ping.GameVersion = "marker-version";
            response.Ping.DataVersion = "data-version";
            response.Ping.DataBuild = 11;
            response.Ping.BaseBuild = 22;
            responses[request] = response;
            return request.Connection.SendAsync(response);
        };
        server.OnRequest = request =>
        {
            // The third one is left unanswered.
            if (request.Id > 3)
            {
                return Task.CompletedTask;
            }

            var response = request.NewResponse();
            if (request.Id == 3)
            {
                response.CreateGame.Error = ResponseCreateGame.Types.Error.MissingMap;
            }

            responses[request] = response;
            return request.Connection.SendAsync(response);
        };
        var options = logContent
            ? new Sc2ClientOptions { Log = lines.Enqueue, LogContent = true }
            : new Sc2ClientOptions { Log = lines.Enqueue };
        using var client = await server.ConnectAsync(options);
        var create = new Request
        {
            CreateGame = new RequestCreateGame
            {
                LocalMap = new LocalMap { MapPath = "marker-map" },
                PlayerSetup =
                {
                    new PlayerSetup { Type = PlayerType.Participant },
                    new PlayerSetup { Type = PlayerType.Participant },
                },
                RandomSeed = 33,
                Realtime = true,
            },
        };

        await client.SendAsync(create);
        await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => client.SendAsync(create));
        await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => client.SendAsync(create, TimeSpan.FromSeconds(1)));

        var requests = server.Requests;
        var logged = lines.ToArray();
        Assert.HasCount(4, logged);
        for (var i = 0; i < logged.Length; i++)
        {
            Console.WriteLine(logged[i]);
            if (!logContent)
            {
                Assert.DoesNotContain("requestContent", logged[i]);
                Assert.DoesNotContain("responseContent", logged[i]);
                Assert.DoesNotContain("marker-map", logged[i]);
                Assert.DoesNotContain("marker-version", logged[i]);
                continue;
            }

            var content = $" requestContent={requests[i].Message}";
            if (responses.TryGetValue(requests[i], out var response))
            {
                content += $" responseContent={response}";
            }

            Assert.EndsWith(content, logged[i]);
        }
    }

    [GeneratedRegex(
        @"^request=(?<request>\S+) id=(?<id>\d+) requestBytes=(?<requestBytes>\d+) elapsedMs=(?<elapsed>\d+\.\d) "
        + @"outcome=(?<outcome>\S+) status=(?<status>\S+)"
        + @"( responseBytes=(?<responseBytes>\d+) errors=\[(?<errors>.*)\])?$")]
    private static partial Regex Record();

    private static Request Ping() => new() { Ping = new RequestPing() };

    private static Request Step() => new() { Step = new RequestStep { Count = 1 } };

    private static Request AvailableMaps() => new() { AvailableMaps = new RequestAvailableMaps() };
}
