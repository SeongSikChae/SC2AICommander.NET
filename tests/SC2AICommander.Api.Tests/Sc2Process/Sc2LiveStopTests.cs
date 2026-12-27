using System.Diagnostics;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveStopTests
{
    [TestMethod]
    [Timeout(180_000)]
    [DataRow(false, DisplayName = "no game")]
    [DataRow(true, DisplayName = "in game")]
    public async Task StopQuitsIdleAndInGame(bool inGame)
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        var process = live.Hold(sc2.ProcessId);
        if (inGame)
        {
            using var connection = await LiveConnection.ConnectAsync(sc2.Port);
            await connection.CreateAndJoinGameAsync();
            await connection.CloseAsync();
        }

        var clock = Stopwatch.StartNew();
        var result = await sc2.StopAsync();

        Console.WriteLine($"{result} {clock.Elapsed}");
        Assert.AreEqual(Sc2StopResult.Exited, result);
        Assert.AreEqual(0, process.ExitCode);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task StopKillsAfterTenSecondsWhileAttached()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        var process = live.Hold(sc2.ProcessId);
        using var attached = await LiveConnection.ConnectAsync(sc2.Port);
        await attached.PingAsync();

        var clock = Stopwatch.StartNew();
        var stop = sc2.StopAsync();
        await Task.Delay(TimeSpan.FromSeconds(9.5) - clock.Elapsed);
        var completedEarly = stop.IsCompleted;
        var endedEarly = process.WaitForExit(0);
        var result = await stop;
        var elapsed = clock.Elapsed;

        Console.WriteLine($"{result} {elapsed}");
        Assert.IsFalse(completedEarly);
        Assert.IsFalse(endedEarly);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(10), elapsed);
        Assert.IsLessThan(TimeSpan.FromSeconds(11.5), elapsed);
        Assert.AreEqual(Sc2StopResult.Killed, result);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task StopReportsExitedWhenAttachedConnectionQuits()
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        var process = live.Hold(sc2.ProcessId);
        using var attached = await LiveConnection.ConnectAsync(sc2.Port);
        await attached.PingAsync();

        var clock = Stopwatch.StartNew();
        var stop = sc2.StopAsync();
        await Task.Delay(TimeSpan.FromSeconds(3));
        await attached.QuitAsync();
        var result = await stop;

        Console.WriteLine($"{result} {clock.Elapsed}");
        Assert.IsLessThan(TimeSpan.FromSeconds(10), clock.Elapsed);
        Assert.AreEqual(Sc2StopResult.Exited, result);
        Assert.AreEqual(0, process.ExitCode);
    }

    [TestMethod]
    [Timeout(180_000)]
    [DataRow("exited")]
    [DataRow("killed")]
    [DataRow("ready timeout")]
    [DataRow("cancellation")]
    public async Task EndedProcessHasNoListener(string ending)
    {
        using var live = LiveSc2.Begin();
        Process process;
        switch (ending)
        {
            case "exited":
            case "killed":
            {
                var sc2 = await live.StartAsync();
                process = live.Hold(sc2.ProcessId);
                using var attached = ending == "killed" ? await LiveConnection.ConnectAsync(sc2.Port) : null;
                var result = await sc2.StopAsync();
                AssertGone(process);
                Assert.AreEqual(ending == "killed" ? Sc2StopResult.Killed : Sc2StopResult.Exited, result);
                break;
            }

            case "ready timeout":
            {
                var launch = Sc2Process.StartAsync(new() { ReadyTimeout = TimeSpan.FromSeconds(3) });
                process = await live.HoldStartingProcessAsync(launch);
                var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(() => launch);
                AssertGone(process);
                Assert.AreEqual(Sc2LaunchFailure.ReadyTimeout, exception.Failure);
                break;
            }

            default:
            {
                using var cancellation = new CancellationTokenSource();
                var launch = Sc2Process.StartAsync(cancellationToken: cancellation.Token);
                process = await live.HoldStartingProcessAsync(launch);
                await Task.Delay(TimeSpan.FromSeconds(2));
                cancellation.Cancel();
                await Assert.ThrowsAsync<OperationCanceledException>(() => launch);
                AssertGone(process);
                break;
            }
        }
    }

    [TestMethod]
    [Timeout(180_000)]
    [DataRow("quit before stop", new[] { Sc2StopResult.Exited, Sc2StopResult.Exited })]
    [DataRow("killed before stop", new[] { Sc2StopResult.Exited })]
    [DataRow("stop after stop", new[] { Sc2StopResult.Exited, Sc2StopResult.Exited })]
    [DataRow("overlapping while attached", new[] { Sc2StopResult.Killed, Sc2StopResult.Killed, Sc2StopResult.Killed })]
    [DataRow("overlapping", new[] { Sc2StopResult.Exited, Sc2StopResult.Exited })]
    public async Task RepeatedAndOverlappingStopsReturnSameResult(string situation, Sc2StopResult[] expected)
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        var process = live.Hold(sc2.ProcessId);
        var results = new List<Sc2StopResult>();
        switch (situation)
        {
            case "quit before stop":
                using (var connection = await LiveConnection.ConnectAsync(sc2.Port))
                {
                    await connection.QuitAsync();
                }

                await process.WaitForExitAsync();
                process.WaitForExit();
                results.Add(await sc2.StopAsync());
                results.Add(await sc2.StopAsync());
                break;
            case "killed before stop":
                process.Kill();
                process.WaitForExit();
                results.Add(await sc2.StopAsync());
                break;
            case "stop after stop":
                results.Add(await sc2.StopAsync());
                results.Add(await sc2.StopAsync());
                break;
            case "overlapping while attached":
                using (var attached = await LiveConnection.ConnectAsync(sc2.Port))
                {
                    var first = sc2.StopAsync();
                    await Task.Delay(TimeSpan.FromSeconds(2));
                    var second = sc2.StopAsync();
                    results.Add(await first);
                    results.Add(await second);
                    results.Add(await sc2.StopAsync());
                }

                break;
            default:
                var one = sc2.StopAsync();
                var other = sc2.StopAsync();
                results.AddRange(await Task.WhenAll(one, other));
                break;
        }

        CollectionAssert.AreEqual(expected, results);
    }

    [TestMethod]
    [Timeout(180_000)]
    [DataRow(false, 1, false)]
    [DataRow(false, 6, true)]
    [DataRow(true, 1, true)]
    [DataRow(true, 6, false)]
    public async Task StopQuitsAfterAttachedConnectionDrops(bool inGame, int dropAfterSeconds, bool closeFirst)
    {
        using var live = LiveSc2.Begin();
        var sc2 = await live.StartAsync();
        var process = live.Hold(sc2.ProcessId);
        using var attached = await LiveConnection.ConnectAsync(sc2.Port);
        if (inGame)
        {
            await attached.CreateAndJoinGameAsync();
        }
        else
        {
            await attached.PingAsync();
        }

        var clock = Stopwatch.StartNew();
        var stop = sc2.StopAsync();
        await Task.Delay(TimeSpan.FromSeconds(dropAfterSeconds));
        if (closeFirst)
        {
            await attached.CloseAsync();
        }
        else
        {
            attached.Dispose();
        }

        var result = await stop;

        Console.WriteLine($"{result} {clock.Elapsed}");
        Assert.IsLessThan(TimeSpan.FromSeconds(10), clock.Elapsed);
        Assert.AreEqual(Sc2StopResult.Exited, result);
        Assert.AreEqual(0, process.ExitCode);
    }

    private static void AssertGone(Process process)
    {
        var ended = process.WaitForExit(0);
        var listeners = LiveSc2.Listeners().Where(row => row.ProcessId == process.Id).ToList();
        Assert.IsTrue(ended);
        Assert.IsEmpty(listeners, string.Join(", ", listeners));
    }
}
