using System.Diagnostics;
using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveClientTests
{
    [TestMethod]
    [Timeout(180_000)]
    public async Task PingAndAvailableMapsAnswer()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        using var client = await ConnectAsync(sc2);

        var ping = await client.SendAsync(Ping());
        var maps = await client.SendAsync(AvailableMaps());

        Assert.AreEqual(Response.ResponseOneofCase.Ping, ping.ResponseCase);
        Assert.AreEqual(Response.ResponseOneofCase.AvailableMaps, maps.ResponseCase);
        Assert.AreEqual((uint)sc2.BaseBuild, ping.Ping.BaseBuild);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task SecondConnectionFails()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        using var attached = await LiveConnection.ConnectAsync(sc2.Port);
        await attached.PingAsync();

        var clock = Stopwatch.StartNew();
        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => Sc2Client.ConnectAsync("127.0.0.1", sc2.Port, new() { Timeout = TimeSpan.FromSeconds(30) }));

        Console.WriteLine($"{exception.Failure} {clock.Elapsed}");
        Assert.AreEqual(Sc2ClientFailure.ConnectFailed, exception.Failure);
        Assert.IsLessThan(TimeSpan.FromSeconds(10), clock.Elapsed);
        await attached.PingAsync();
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task StatusIsKnownRightAfterConnect()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        using (var client = await ConnectAsync(sc2))
        {
            Assert.AreEqual(Status.Launched, client.Status);
            await client.SendAsync(CreateGame());
            await client.SendAsync(JoinGame());
        }

        using var reconnected = await ConnectAsync(sc2);

        Assert.AreEqual(Status.InGame, reconnected.Status);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task IdleClientStaysConnected()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        using var client = await ConnectAsync(sc2);
        await Task.Delay(TimeSpan.FromSeconds(65));

        var first = await client.SendAsync(Ping());
        var maps = await client.SendAsync(AvailableMaps());
        var last = await client.SendAsync(Ping());

        Assert.AreEqual(Response.ResponseOneofCase.Ping, first.ResponseCase);
        Assert.AreEqual(Response.ResponseOneofCase.AvailableMaps, maps.ResponseCase);
        Assert.AreEqual(Response.ResponseOneofCase.Ping, last.ResponseCase);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task KilledSc2EndsAllRequests()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        var process = live.Hold(sc2.ProcessId);
        using var client = await ConnectAsync(sc2);
        await client.SendAsync(CreateGame());
        var join = client.SendAsync(JoinGame(), TimeSpan.FromSeconds(60));
        var queued = client.SendAsync(Ping(), TimeSpan.FromSeconds(60));
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.IsFalse(join.IsCompleted);
        Assert.IsFalse(queued.IsCompleted);

        var clock = Stopwatch.StartNew();
        process.Kill();
        await AssertLostAsync(join);
        await AssertLostAsync(queued);
        var waiting = clock.Elapsed;
        clock.Restart();
        await AssertLostAsync(client.SendAsync(Ping()));
        var later = clock.Elapsed;

        Console.WriteLine($"{waiting} {later}");
        Assert.IsLessThan(TimeSpan.FromSeconds(10), waiting);
        Assert.IsLessThan(TimeSpan.FromSeconds(1), later);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task RejectedRequestIsReported()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        using var client = await ConnectAsync(sc2);

        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => client.SendAsync(JoinGame()));

        Console.WriteLine(string.Join(" | ", exception.Errors));
        Assert.AreEqual(Sc2ClientFailure.RequestFailed, exception.Failure);
        Assert.IsNotNull(exception.Response);
        CollectionAssert.AreEqual(exception.Response.Error.ToArray(), exception.Errors.ToArray());
        Assert.IsNotEmpty(exception.Errors);
        Assert.IsTrue(exception.Errors.Any(error => error.Contains("CreateGame", StringComparison.Ordinal)));
        Assert.AreEqual(Status.Launched, exception.Status);
        Assert.AreEqual(Status.Launched, exception.Response.Status);
        Assert.AreEqual(Status.Launched, client.Status);
        var ping = await client.SendAsync(Ping());
        Assert.AreEqual(Response.ResponseOneofCase.Ping, ping.ResponseCase);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task StatusFollowsGameFlow()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        using var client = await ConnectAsync(sc2);
        var steps = new (Request Request, Status Status)[]
        {
            (CreateGame(), Status.InitGame),
            (JoinGame(), Status.InGame),
            (new Request { LeaveGame = new RequestLeaveGame() }, Status.Launched),
            (CreateGame(), Status.InitGame),
            (JoinGame(), Status.InGame),
        };
        foreach (var (request, status) in steps)
        {
            var response = await client.SendAsync(request);
            Assert.AreEqual(response.Status, client.Status, request.RequestCase.ToString());
            Assert.AreEqual(status, client.Status, request.RequestCase.ToString());
        }

        var unreadable = Enumerable.Range(0, 4096).Select(i => (byte)(i * 7)).ToArray();
        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => client.SendAsync(new Request
        {
            StartReplay = new RequestStartReplay
            {
                ReplayData = ByteString.CopyFrom(unreadable),
                ObservedPlayerId = 1,
                Options = new InterfaceOptions { Raw = true },
            },
        }));

        Console.WriteLine(string.Join(" | ", exception.Errors));
        Assert.AreEqual(Sc2ClientFailure.RequestFailed, exception.Failure);
        Assert.AreEqual(Status.Launched, exception.Status);
        Assert.AreEqual(Status.Launched, client.Status);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task CanceledRealtimeObservationKeepsSc2Alive()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        var process = live.Hold(sc2.ProcessId);
        using var client = await ConnectAsync(sc2);
        await client.SendAsync(CreateGame(realtime: true));
        await client.SendAsync(JoinGame());
        var observed = await client.SendAsync(new Request { Observation = new RequestObservation() });
        var gameLoop = observed.Observation.Observation.GameLoop + 224;
        using var cancellation = new CancellationTokenSource();
        var later = client.SendAsync(
            new Request { Observation = new RequestObservation { GameLoop = gameLoop } },
            cancellationToken: cancellation.Token);
        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.IsFalse(later.IsCompleted);

        cancellation.Cancel();
        var first = client.SendAsync(Ping());
        await Assert.ThrowsAsync<OperationCanceledException>(() => later);
        Assert.AreEqual(Response.ResponseOneofCase.Ping, (await first).ResponseCase);
        await Task.Delay(TimeSpan.FromSeconds(5));
        var second = await client.SendAsync(Ping());

        Assert.AreEqual(Response.ResponseOneofCase.Ping, second.ResponseCase);
        Assert.IsFalse(process.HasExited);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task DisposedClientLeavesSc2Connectable()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        var process = live.Hold(sc2.ProcessId);
        using (var client = await ConnectAsync(sc2))
        {
            await client.SendAsync(Ping());
        }

        using var reconnected = await ConnectAsync(sc2);
        var ping = await reconnected.SendAsync(Ping());

        Assert.AreEqual(Response.ResponseOneofCase.Ping, ping.ResponseCase);
        Assert.IsFalse(process.HasExited);
    }

    private static Task<Sc2Client> ConnectAsync(Sc2Process sc2) => Sc2Client.ConnectAsync("127.0.0.1", sc2.Port);

    private static async Task AssertLostAsync(Task<Response> call)
    {
        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => call);
        Assert.AreEqual(Sc2ClientFailure.ConnectionLost, exception.Failure);
    }

    private static Request Ping() => new() { Ping = new RequestPing() };

    private static Request AvailableMaps() => new() { AvailableMaps = new RequestAvailableMaps() };

    private static Request CreateGame(bool realtime = false) => new()
    {
        CreateGame = new RequestCreateGame
        {
            LocalMap = new LocalMap
            {
                MapPath = Path.Combine(AppContext.BaseDirectory, "TestData", "Maps", "AcropolisLE.SC2Map"),
            },
            PlayerSetup =
            {
                new PlayerSetup { Type = PlayerType.Participant },
                new PlayerSetup { Type = PlayerType.Computer, Race = Race.Terran, Difficulty = Difficulty.VeryEasy },
            },
            Realtime = realtime,
        },
    };

    private static Request JoinGame() => new()
    {
        JoinGame = new RequestJoinGame { Race = Race.Terran, Options = new InterfaceOptions { Raw = true } },
    };
}
