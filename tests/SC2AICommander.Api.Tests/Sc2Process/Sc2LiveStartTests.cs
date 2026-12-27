using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveStartTests
{
    private const int PortTakenExitCode = 0x20010000;

    [TestMethod]
    [Timeout(60_000)]
    public async Task DefaultInstallationIsFoundThroughDocuments()
    {
        LiveSc2.RequireLiveTests();
        var defaultDocuments = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents");
        if (string.Equals(LiveSc2.DocumentsFolder, defaultDocuments, StringComparison.OrdinalIgnoreCase))
        {
            Assert.Inconclusive("The documents folder of this PC has not been moved.");
        }

        var installed = Directory.EnumerateDirectories(Path.Combine(LiveSc2.InstallFolder(), "Versions"), "Base*")
            .Select(folder => int.Parse(Path.GetFileName(folder)["Base".Length..]))
            .Order()
            .ToArray();

        var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(
            () => Sc2Process.StartAsync(new() { BaseBuild = 1 }));

        Assert.AreEqual(Sc2LaunchFailure.BuildNotInstalled, exception.Failure);
        Assert.IsNotEmpty(installed);
        CollectionAssert.AreEqual(installed, exception.InstalledBuilds.ToArray());
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task ListensOnLoopbackInAWindow()
    {
        using var live = LiveSc2.Begin();
        var before = LiveSc2.Listeners().Select(row => row.Port).ToHashSet();

        var sc2 = await live.StartAsync();

        var rows = LiveSc2.Listeners();
        Assert.DoesNotContain(sc2.Port, before);
        var onPort = rows.Where(row => row.Port == sc2.Port).ToList();
        Assert.HasCount(1, onPort);
        Assert.AreEqual(IPAddress.Loopback, onPort[0].Address);
        Assert.AreEqual(sc2.ProcessId, onPort[0].ProcessId);
        var own = rows.Where(row => row.ProcessId == sc2.ProcessId).ToList();
        Assert.IsTrue(own.All(row => row.Address.Equals(IPAddress.Loopback)), string.Join(", ", own));

        using var process = Process.GetProcessById(sc2.ProcessId);
        var window = LiveSc2.Window(process);
        Console.WriteLine($"{window} {window.Bounds.Left},{window.Bounds.Top},{window.Bounds.Right},{window.Bounds.Bottom}");
        Console.WriteLine(string.Join(", ", own));
        Assert.IsTrue(window.Visible);
        Assert.IsTrue(window.HasCaption);
        Assert.IsFalse(window.CoversScreen);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task ReturnedProcessAnswersPing()
    {
        using var live = LiveSc2.Begin();

        var sc2 = await live.StartAsync();
        var ping = await LiveConnection.PingOnceAsync(sc2.Port);

        Assert.AreEqual(sc2.ProcessId, LiveSc2.ListenerOwner(sc2.Port));
        Assert.AreEqual((uint)sc2.BaseBuild, ping.BaseBuild);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task SilentProgramOnPortIsExitedBeforeReady()
    {
        using var live = LiveSc2.Begin();
        var listeners = new List<TcpListener>();
        var environment = new Sc2LaunchEnvironment
        {
            NextPortCandidate = () =>
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                listeners.Add(listener);
                return ((IPEndPoint)listener.LocalEndpoint).Port;
            },
        };
        try
        {
            var clock = Stopwatch.StartNew();

            var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(
                () => Sc2Launcher.LaunchAsync(new(), environment, CancellationToken.None));

            Console.WriteLine($"{clock.Elapsed} {exception.Message}");
            Assert.IsLessThan(TimeSpan.FromSeconds(60), clock.Elapsed);
            Assert.AreEqual(Sc2LaunchFailure.ExitedBeforeReady, exception.Failure);
            Assert.AreEqual(PortTakenExitCode, exception.ExitCode);
        }
        finally
        {
            listeners.ForEach(listener => listener.Stop());
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task ReadyTimeoutLeavesNoProcess()
    {
        using var live = LiveSc2.Begin();
        var clock = Stopwatch.StartNew();

        var launch = Sc2Process.StartAsync(new() { ReadyTimeout = TimeSpan.FromSeconds(3) });
        var process = await live.HoldStartingProcessAsync(launch);
        var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(() => launch);

        var elapsed = clock.Elapsed;
        Console.WriteLine(elapsed);
        Assert.AreEqual(Sc2LaunchFailure.ReadyTimeout, exception.Failure);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(3), elapsed);
        Assert.IsLessThan(TimeSpan.FromSeconds(6), elapsed);
        Assert.IsTrue(process.WaitForExit(0));
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task DefaultReadyTimeoutElapsesBeforeFailing()
    {
        LiveSc2.RequireLiveTests();
        using var fake = FakeSc2.Create().AddRunningBuild(100);
        var clock = Stopwatch.StartNew();

        var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(
            () => Sc2Process.StartAsync(new() { InstallFolder = fake.Folder }));

        var elapsed = clock.Elapsed;
        Console.WriteLine(elapsed);
        Assert.AreEqual(Sc2LaunchFailure.ReadyTimeout, exception.Failure);
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(120), elapsed);
        Assert.IsLessThan(TimeSpan.FromSeconds(125), elapsed);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task CancellationLeavesNoProcess()
    {
        using var live = LiveSc2.Begin();
        using var cancellation = new CancellationTokenSource();

        var launch = Sc2Process.StartAsync(cancellationToken: cancellation.Token);
        var process = await live.HoldStartingProcessAsync(launch);
        await Task.Delay(TimeSpan.FromSeconds(2));
        var canceled = Stopwatch.StartNew();
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => launch);

        Assert.IsLessThan(TimeSpan.FromSeconds(5), canceled.Elapsed);
        Assert.IsTrue(process.WaitForExit(0));
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task BecomesReadyAfterExecuteInfoIsUnlocked()
    {
        using var live = LiveSc2.Begin();
        using var fake = FakeSc2.Create();
        var documents = fake.WriteExecuteInfo(FakeSc2.ExecuteInfoLine(LiveSc2.ExecuteInfoExecutable()));
        using var locked = new FileStream(
            Path.Combine(documents, "StarCraft II", "ExecuteInfo.txt"), FileMode.Open, FileAccess.Read, FileShare.None);
        var unlock = Task.Delay(TimeSpan.FromSeconds(3))
            .ContinueWith(_ => locked.Dispose(), TaskScheduler.Default);
        var clock = Stopwatch.StartNew();

        var sc2 = await Sc2Launcher.LaunchAsync(
            new(), new() { DocumentsFolder = documents }, CancellationToken.None);
        live.Hold(sc2.ProcessId);

        Console.WriteLine(clock.Elapsed);
        await unlock;
        Assert.IsGreaterThanOrEqualTo(TimeSpan.FromSeconds(3), clock.Elapsed);
        await LiveConnection.PingOnceAsync(sc2.Port);
    }

    [TestMethod]
    [Timeout(180_000)]
    public async Task ConcurrentStartsUseDifferentPorts()
    {
        using var live = LiveSc2.Begin();

        var started = await Task.WhenAll(live.StartAsync(), live.StartAsync());

        Assert.AreNotEqual(started[0].Port, started[1].Port);
        foreach (var sc2 in started)
        {
            Assert.AreEqual(sc2.ProcessId, LiveSc2.ListenerOwner(sc2.Port));
            await LiveConnection.PingOnceAsync(sc2.Port);
        }
    }

    [TestMethod]
    [Timeout(300_000)]
    public async Task OtherAndCollectedInstancesKeepRunning()
    {
        using var live = LiveSc2.Begin();
        var first = await live.StartAsync();
        var second = await live.StartAsync();

        await first.StopAsync();
        await LiveConnection.PingOnceAsync(second.Port);

        var failed = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(
            () => Sc2Process.StartAsync(new() { ReadyTimeout = TimeSpan.FromSeconds(3) }));
        Assert.AreEqual(Sc2LaunchFailure.ReadyTimeout, failed.Failure);
        await LiveConnection.PingOnceAsync(second.Port);

        var (reference, port, processId) = LaunchAndDrop();
        live.Hold(processId);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        await Task.Delay(TimeSpan.FromSeconds(2));

        Assert.IsFalse(reference.IsAlive);
        await LiveConnection.PingOnceAsync(port);
    }

    // Not inlined so that no local of the test keeps the returned object alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Reference, int Port, int ProcessId) LaunchAndDrop()
    {
        var sc2 = Sc2Process.StartAsync().GetAwaiter().GetResult();
        return (new WeakReference(sc2), sc2.Port, sc2.ProcessId);
    }
}
