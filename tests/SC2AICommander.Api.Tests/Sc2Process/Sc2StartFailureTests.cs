using System.Diagnostics;
using System.Net.WebSockets;
using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2StartFailureTests
{
    private const int PortTakenExitCode = 0x20010000;

    [TestMethod]
    [Timeout(60_000)]
    public async Task ImpostorOnPortIsNotReady()
    {
        using var fake = FakeSc2.Create().AddExitingBuild(100, PortTakenExitCode, delayMilliseconds: 3000);
        ImpostorApiServer? impostor = null;
        var port = 0;
        var environment = new Sc2LaunchEnvironment
        {
            NextPortCandidate = () =>
            {
                impostor?.Dispose();
                port = Sc2PortReservations.NextFreeCandidate();
                impostor = new ImpostorApiServer(port);
                return port;
            },
        };
        try
        {
            var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(() => Sc2Launcher.LaunchAsync(
                new() { InstallFolder = fake.Folder }, environment, CancellationToken.None));

            Assert.AreEqual(Sc2LaunchFailure.ExitedBeforeReady, exception.Failure);
            Assert.AreEqual(PortTakenExitCode, exception.ExitCode);

            // The impostor does answer a ping, so only the port owner check kept it from counting as ready.
            using var client = new ClientWebSocket();
            await client.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/sc2api"), CancellationToken.None);
            await client.SendAsync(
                new Request { Ping = new RequestPing() }.ToByteArray(),
                WebSocketMessageType.Binary,
                endOfMessage: true,
                CancellationToken.None);
            var buffer = new byte[4096];
            var received = await client.ReceiveAsync(buffer.AsMemory(), CancellationToken.None);
            var response = Response.Parser.ParseFrom(buffer, 0, received.Count);
            Assert.AreEqual(100u, response.Ping.BaseBuild);
        }
        finally
        {
            impostor?.Dispose();
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(0)]
    [DataRow(PortTakenExitCode)]
    public async Task ExitBeforeReadyReportsExitCode(int exitCode)
    {
        using var fake = FakeSc2.Create().AddExitingBuild(100, exitCode);
        var clock = Stopwatch.StartNew();

        var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(
            () => Sc2Process.StartAsync(new() { InstallFolder = fake.Folder }));

        Assert.IsLessThan(TimeSpan.FromSeconds(30), clock.Elapsed);
        Assert.AreEqual(Sc2LaunchFailure.ExitedBeforeReady, exception.Failure);
        Assert.AreEqual(exitCode, exception.ExitCode);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task ReadyTimeoutEndsFakeProcess()
    {
        using var fake = FakeSc2.Create().AddRunningBuild(100);
        var clock = Stopwatch.StartNew();

        var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(() => Sc2Process.StartAsync(
            new() { InstallFolder = fake.Folder, ReadyTimeout = TimeSpan.FromSeconds(2) }));

        var elapsed = clock.Elapsed;
        Assert.AreEqual(Sc2LaunchFailure.ReadyTimeout, exception.Failure);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(2), elapsed);
        Assert.IsLessThan(TimeSpan.FromSeconds(5), elapsed);
        Assert.IsFalse(FakeSc2.IsRunning(fake.StartedProcessId(100)!.Value));
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CancellationStopsFakeProcess(bool canceledBeforeTheCall)
    {
        using var fake = FakeSc2.Create(withSupport64: !canceledBeforeTheCall).AddRunningBuild(100);
        using var cancellation = new CancellationTokenSource();
        var canceled = new Stopwatch();
        cancellation.Token.Register(canceled.Start);
        if (canceledBeforeTheCall)
        {
            cancellation.Cancel();
        }

        var launch = Sc2Process.StartAsync(new() { InstallFolder = fake.Folder }, cancellation.Token);
        using var started = canceledBeforeTheCall ? null : await OpenStartedProcessAsync(fake, launch);
        if (!canceledBeforeTheCall)
        {
            cancellation.CancelAfter(TimeSpan.FromSeconds(1));
        }

        await Assert.ThrowsAsync<OperationCanceledException>(() => launch);

        if (started is null)
        {
            Assert.IsFalse(fake.AnyStarted());
        }
        else
        {
            Assert.IsTrue(started.WaitForExit(0));
        }

        Assert.IsLessThan(TimeSpan.FromSeconds(5), canceled.Elapsed);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(6, true)]
    [DataRow(3, false)]
    public async Task LockedExecuteInfoCountsAgainstReadyTimeout(int timeoutSeconds, bool unlocked)
    {
        using var fake = FakeSc2.Create(withSupport64: unlocked).AddRunningBuild(100);
        var documents = fake.WriteExecuteInfo(FakeSc2.ExecuteInfoLine(fake.ExecutablePath(100)));
        using var locked = new FileStream(
            Path.Combine(documents, "StarCraft II", "ExecuteInfo.txt"), FileMode.Open, FileAccess.Read, FileShare.None);
        var unlock = unlocked
            ? Task.Delay(TimeSpan.FromSeconds(3)).ContinueWith(_ => locked.Dispose(), TaskScheduler.Default)
            : Task.CompletedTask;
        var clock = Stopwatch.StartNew();

        var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(() => Sc2Launcher.LaunchAsync(
            new() { ReadyTimeout = TimeSpan.FromSeconds(timeoutSeconds) },
            new() { DocumentsFolder = documents },
            CancellationToken.None));

        var elapsed = clock.Elapsed;
        await unlock;
        Assert.AreEqual(Sc2LaunchFailure.ReadyTimeout, exception.Failure);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(timeoutSeconds), elapsed);
        Assert.IsLessThan(TimeSpan.FromSeconds(timeoutSeconds + 2), elapsed);
        Assert.HasCount(unlocked ? 1 : 0, fake.Log(100));
    }

    /// <summary>
    /// Waits for the fake of build 100 to start and opens its handle, which still names it after it has ended.
    /// </summary>
    private static async Task<Process> OpenStartedProcessAsync(FakeSc2 fake, Task launch)
    {
        int? processId;
        while ((processId = fake.StartedProcessId(100)) is null)
        {
            Assert.IsFalse(launch.IsCompleted, "The launch ended before the fake program started.");
            await Task.Delay(TimeSpan.FromMilliseconds(20));
        }

        var process = Process.GetProcessById(processId.Value);
        _ = process.SafeHandle;
        return process;
    }
}
