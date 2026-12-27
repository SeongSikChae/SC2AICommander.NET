using System.Diagnostics;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

/// <summary>Tests without SC2 that wait for minutes. They run when <c>SC2_LIVE_TESTS</c> is <c>1</c>.</summary>
[TestClass]
public class Sc2ClientLongWaitTests
{
    [TestMethod]
    [Timeout(180_000)]
    public async Task IdleAndWaitingClientSendsNoFrames()
    {
        LiveSc2.RequireLiveTests();
        var wait = TimeSpan.FromSeconds(65);
        using var idleServer = new FakeApiServer();
        using var busyServer = new FakeApiServer();
        busyServer.OnRequest = async request =>
        {
            await Task.Delay(wait);
            await request.AnswerAsync();
        };
        using var idle = await idleServer.ConnectAsync();
        using var busy = await busyServer.ConnectAsync();

        var call = busy.SendAsync(Ping());
        await Task.WhenAll(call, Task.Delay(wait));

        Assert.HasCount(1, idleServer.Frames);
        Assert.HasCount(2, busyServer.Frames);
        Assert.AreEqual(2, busyServer.Frames[1].Opcode);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task DefaultTimeoutIsTwoMinutes()
    {
        LiveSc2.RequireLiveTests();
        Assert.AreEqual(TimeSpan.FromSeconds(120), new Sc2ClientOptions().Timeout);
        using var silentPing = new FakeApiServer();
        silentPing.OnPing = _ => Task.CompletedTask;
        using var silentRequest = new FakeApiServer();
        silentRequest.OnRequest = _ => Task.CompletedTask;
        using var client = await silentRequest.ConnectAsync();

        var connect = MeasureTimeoutAsync(() => silentPing.ConnectAsync());
        var request = MeasureTimeoutAsync(() => client.SendAsync(Ping()));

        foreach (var elapsed in await Task.WhenAll(connect, request))
        {
            Console.WriteLine(elapsed);
            Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(120), elapsed);
            Assert.IsLessThan(TimeSpan.FromSeconds(125), elapsed);
        }
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task InfiniteTimeoutOutlivesTwoMinutes()
    {
        LiveSc2.RequireLiveTests();
        static async Task AnswerLateAsync(FakeRequest request)
        {
            await Task.Delay(TimeSpan.FromSeconds(125));
            await request.AnswerAsync();
        }

        var infinite = new Sc2ClientOptions { Timeout = Timeout.InfiniteTimeSpan };
        using var latePing = new FakeApiServer { OnPing = AnswerLateAsync };
        using var lateForClient = new FakeApiServer { OnRequest = AnswerLateAsync };
        using var lateForRequest = new FakeApiServer { OnRequest = AnswerLateAsync };
        using var unlimited = await lateForClient.ConnectAsync(infinite);
        using var limited = await lateForRequest.ConnectAsync();

        var connect = latePing.ConnectAsync(infinite);
        var byClient = unlimited.SendAsync(Ping());
        var byRequest = limited.SendAsync(Ping(), Timeout.InfiniteTimeSpan);

        using var connected = await connect;
        Assert.AreEqual(Response.ResponseOneofCase.Ping, (await byClient).ResponseCase);
        Assert.AreEqual(Response.ResponseOneofCase.Ping, (await byRequest).ResponseCase);
    }

    private static async Task<TimeSpan> MeasureTimeoutAsync(Func<Task> call)
    {
        var clock = Stopwatch.StartNew();
        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(call);
        Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
        return clock.Elapsed;
    }

    private static Request Ping() => new() { Ping = new RequestPing() };
}
