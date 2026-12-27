using System.Diagnostics;
using System.Net;

namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2ProcessEndTests
{
    private static readonly TimeSpan ListenerLingers = TimeSpan.FromMilliseconds(500);

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("launch timeout")]
    [DataRow("launch cancellation")]
    [DataRow("stop of an ended process")]
    [DataRow("stop of a running process")]
    public async Task CompletesOnlyAfterOwnListenersAreGone(string situation)
    {
        using var fake = FakeSc2.Create();
        if (situation == "stop of an ended process")
        {
            fake.AddExitingBuild(100);
        }
        else
        {
            fake.AddRunningBuild(100);
        }

        var port = Sc2PortReservations.NextFreeCandidate();
        Process? watched = null;
        var environment = new Sc2LaunchEnvironment
        {
            NextPortCandidate = () => port,
            ReadTcpListeners = () =>
            {
                List<TcpListenerRow> rows =
                [
                    new(IPAddress.Loopback, port, Environment.ProcessId),
                    new(IPAddress.Loopback, 6119, Environment.ProcessId),
                ];
                watched ??= fake.StartedProcessId(100) is { } id ? Watch(id) : null;
                if (watched is not null
                    && (!watched.WaitForExit(0) || DateTime.Now - watched.ExitTime < ListenerLingers))
                {
                    rows.Add(new(IPAddress.Loopback, 6119, watched.Id));
                }

                return rows;
            },
        };
        try
        {
            var clock = Stopwatch.StartNew();
            switch (situation)
            {
                case "launch timeout":
                    var exception = await Assert.ThrowsExactlyAsync<Sc2LaunchException>(() => Sc2Launcher.LaunchAsync(
                        new() { InstallFolder = fake.Folder, ReadyTimeout = TimeSpan.FromSeconds(2) },
                        environment,
                        CancellationToken.None));
                    Assert.AreEqual(Sc2LaunchFailure.ReadyTimeout, exception.Failure);
                    break;
                case "launch cancellation":
                    using (var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(1)))
                    {
                        await Assert.ThrowsAsync<OperationCanceledException>(() => Sc2Launcher.LaunchAsync(
                            new() { InstallFolder = fake.Folder }, environment, cancellation.Token));
                    }

                    break;
                default:
                    var process = Process.Start(new ProcessStartInfo(fake.ExecutablePath(100))
                    {
                        UseShellExecute = false,
                    })!;
                    watched = Watch(process.Id);
                    if (situation == "stop of an ended process")
                    {
                        process.WaitForExit();
                    }

                    var sc2 = new WindowsSc2Process(process, port, baseBuild: 100, environment);
                    var expected = situation == "stop of an ended process" ? Sc2StopResult.Exited : Sc2StopResult.Killed;
                    Assert.AreEqual(expected, await sc2.StopAsync());
                    break;
            }

            var completed = DateTime.Now;
            var elapsed = clock.Elapsed;
            Assert.IsNotNull(watched);
            Assert.IsTrue(watched.WaitForExit(0));
            Assert.IsGreaterThanOrEqualTo(ListenerLingers, completed - watched.ExitTime);
            Assert.IsLessThan(TimeSpan.FromSeconds(situation == "stop of a running process" ? 25 : 15), elapsed);
        }
        finally
        {
            if (watched is not null)
            {
                watched.Kill();
                watched.WaitForExit();
                watched.Dispose();
            }
        }
    }

    // Opening the handle now keeps the exit time readable after the process is gone.
    private static Process Watch(int processId)
    {
        var process = Process.GetProcessById(processId);
        _ = process.SafeHandle;
        return process;
    }
}
