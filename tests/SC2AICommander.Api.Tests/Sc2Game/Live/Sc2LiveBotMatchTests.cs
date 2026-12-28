using System.Net;
using System.Net.Sockets;
using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveBotMatchTests
{
    [TestMethod]
    [Timeout(240_000)]
    public async Task EachSideAdvancesByItsStepSize()
    {
        using var live = LiveSc2.Begin();
        using var one = await LivePlayer.StartAsync(live);
        using var two = await LivePlayer.StartAsync(live);
        var (first, second) = await Sc2Game.CreateBotMatchAsync(
            one.Client,
            two.Client,
            new() { MapPath = LiveGame.Map },
            LiveGame.Player(stepSize: 7),
            LiveGame.Player(stepSize: 12));
        using var stop = new CancellationTokenSource();
        var firstLoops = new List<uint>();

        var secondSide = LiveGame.AdvanceAsync(second, 6);
        async Task AdvanceFirstAsync()
        {
            while (!secondSide.IsCompleted)
            {
                firstLoops.Add((await first.AdvanceAsync(stop.Token)).Observation.GameLoop);
            }
        }

        var firstSide = AdvanceFirstAsync();
        var secondLoops = await secondSide;
        await stop.CancelAsync();
        try
        {
            await firstSide;
        }
        catch (OperationCanceledException)
        {
            // The advance that was still waiting for the second side.
        }

        Console.WriteLine($"first: {string.Join(" ", firstLoops)} / second: {string.Join(" ", secondLoops)}");
        Assert.HasCount(6, secondLoops);
        Assert.IsGreaterThanOrEqualTo(6, firstLoops.Count);
        AssertStepsOf(7, firstLoops);
        AssertStepsOf(12, secondLoops);
    }

    [TestMethod]
    [Timeout(240_000)]
    [DataRow(0, DisplayName = "(1) both lose their units")]
    [DataRow(1, DisplayName = "(2) the first leaves")]
    [DataRow(2, DisplayName = "(3) the second SC2 ends")]
    public async Task RemainingSideGetsTheResults(int end)
    {
        using var live = LiveSc2.Begin();
        using var one = await LivePlayer.StartAsync(live);
        using var two = await LivePlayer.StartAsync(live);
        var (first, second) = await LiveGame.CreateBotMatchAsync(one, two);
        await LiveGame.AdvanceBothAsync(first, second, 2);

        switch (end)
        {
            case 0:
                await LiveGame.KillBothAsync(one.Client, two.Client);
                await LiveGame.PlayBothToResultsAsync(first, second);
                await AssertResultsAsync(first, Result.Tie);
                await AssertResultsAsync(second, Result.Tie);
                break;
            case 1:
                await first.LeaveAsync();
                Assert.IsNotEmpty((await second.AdvanceAsync()).PlayerResult);
                await AssertResultsAsync(second, Result.Victory);
                break;
            default:
                using (var process = System.Diagnostics.Process.GetProcessById(two.Sc2.ProcessId))
                {
                    process.Kill();
                    await process.WaitForExitAsync();
                }

                Assert.IsNotEmpty((await first.AdvanceAsync()).PlayerResult);
                await AssertResultsAsync(first, Result.Victory);
                break;
        }
    }

    [TestMethod]
    [Timeout(300_000)]
    [DataRow(false, DisplayName = "(1) canceled")]
    [DataRow(true, DisplayName = "(2) opponent timeout")]
    public async Task AdvanceContinuesAfterCancelOrTimeout(bool timesOut)
    {
        using var live = LiveSc2.Begin();
        using var one = await LivePlayer.StartAsync(live);
        using var two = await LivePlayer.StartAsync(live);
        var (first, second) = await LiveGame.CreateBotMatchAsync(
            one, two, opponentTimeout: timesOut ? TimeSpan.FromSeconds(60) : null);

        async Task<(uint First, uint Second)> AdvanceBothOnceAsync()
        {
            var one1 = LiveGame.AdvanceAsync(first, 1);
            var two1 = LiveGame.AdvanceAsync(second, 1);
            await Task.WhenAll(one1, two1);
            return ((await one1)[0], (await two1)[0]);
        }

        var start = await AdvanceBothOnceAsync();
        if (timesOut)
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => first.AdvanceAsync());
            Assert.AreEqual(Sc2ClientFailure.Timeout, exception.Failure);
        }
        else
        {
            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await Assert.ThrowsAsync<OperationCanceledException>(() => first.AdvanceAsync(cancellation.Token));
        }

        await second.AdvanceAsync();
        var mark = one.Sent.Count;
        var after = await AdvanceBothOnceAsync();
        Console.WriteLine($"{start} {after}");
        Assert.AreEqual(one.Sent.Observations(mark).Single().Observation.GameLoop, after.First);
        Assert.AreEqual((long)start.First - start.Second, (long)after.First - after.Second);

        await LiveGame.KillBothAsync(one.Client, two.Client);
        await LiveGame.PlayBothToResultsAsync(first, second);
        Assert.IsNotNull(first.Results);
        Assert.IsNotNull(second.Results);
    }

    [TestMethod]
    [Timeout(300_000)]
    [DataRow(false, DisplayName = "(1) step mode")]
    [DataRow(true, DisplayName = "(2) realtime")]
    public async Task BothSidesPlayToTheSameResults(bool realtime)
    {
        using var live = LiveSc2.Begin();
        using var one = await LivePlayer.StartAsync(live);
        using var two = await LivePlayer.StartAsync(live);
        var (first, second) = await Sc2Game.CreateBotMatchAsync(
            one.Client,
            two.Client,
            new() { MapPath = LiveGame.Map, Realtime = realtime },
            new() { Race = Race.Zerg },
            new() { Race = Race.Protoss });

        Assert.AreSame(one.Client, first.Client);
        Assert.AreSame(two.Client, second.Client);
        Assert.AreNotEqual(first.PlayerId, second.PlayerId);
        await AssertRaceAsync(first, Race.Zerg);
        await AssertRaceAsync(second, Race.Protoss);

        await LiveGame.AdvanceBothAsync(first, second, 3);
        await LiveGame.KillOwnUnitsAsync(one.Client);
        await LiveGame.PlayBothToResultsAsync(first, second);

        CollectionAssert.AreEqual(
            LiveGame.Pairs(first.Results!).ToArray(), LiveGame.Pairs(second.Results!).ToArray());
        Assert.AreEqual(Result.Defeat, first.Result);
    }

    [TestMethod]
    [Timeout(240_000)]
    public async Task JoinPortsAreDistinctAndFree()
    {
        using var live = LiveSc2.Begin();
        using var one = await LivePlayer.StartAsync(live);
        using var two = await LivePlayer.StartAsync(live);
        var held = new List<Socket>();
        try
        {
            var taken = new List<int>();
            for (var i = 0; i < 40; i++)
            {
                var tcp = i < 20;
                var socket = new Socket(
                    AddressFamily.InterNetwork,
                    tcp ? SocketType.Stream : SocketType.Dgram,
                    tcp ? ProtocolType.Tcp : ProtocolType.Udp);
                held.Add(socket);
                socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                if (tcp)
                {
                    socket.Listen();
                }

                taken.Add(((IPEndPoint)socket.LocalEndPoint!).Port);
            }

            await LiveGame.CreateBotMatchAsync(one, two);

            var join = one.Sent.Of(RequestCase.JoinGame).Single().Request.JoinGame;
            var client = join.ClientPorts.Single();
            int[] ports = [join.ServerPorts.GamePort, join.ServerPorts.BasePort, client.GamePort, client.BasePort];
            Console.WriteLine(string.Join(" ", ports));
            Assert.HasCount(4, ports.Distinct());
            Assert.IsEmpty(ports.Intersect(taken));
        }
        finally
        {
            foreach (var socket in held)
            {
                socket.Dispose();
            }
        }
    }

    // The first step of a side can go further than its size, and every later one goes exactly that far.
    private static void AssertStepsOf(uint size, IReadOnlyList<uint> loops)
    {
        Assert.IsGreaterThanOrEqualTo(size, loops[0]);
        for (var i = 1; i < loops.Count; i++)
        {
            Assert.AreEqual(loops[i - 1] + size, loops[i]);
        }
    }

    private static async Task AssertResultsAsync(Sc2Game game, Result expected)
    {
        var observation = await LiveGame.ObserveAsync(game.Client);
        CollectionAssert.AreEqual(observation.PlayerResult.ToArray(), game.Results!.ToArray());
        Assert.AreEqual(game.Results!.Single(result => result.PlayerId == game.PlayerId).Result, game.Result);
        Assert.AreEqual(expected, game.Result);
    }

    private static async Task AssertRaceAsync(Sc2Game game, Race race)
    {
        var info = (await game.Client.SendAsync(new Request { GameInfo = new RequestGameInfo() })).GameInfo;
        Assert.AreEqual(race, info.PlayerInfo.Single(p => p.PlayerId == game.PlayerId).RaceRequested);
    }
}
