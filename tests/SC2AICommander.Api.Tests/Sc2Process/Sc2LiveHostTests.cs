using System.Diagnostics;
using System.Text;

namespace SC2AICommander.Api.Tests;

/// <summary>What happens to SC2 when the program that launched it ends. A child test run plays the program.</summary>
[TestClass]
[DoNotParallelize]
public class Sc2LiveHostTests
{
    internal const string EndingVariable = "SC2_HOST_CHILD_ENDING";
    internal const string PhaseVariable = "SC2_HOST_CHILD_PHASE";
    internal const string FolderVariable = "SC2_HOST_CHILD_FOLDER";
    internal const string ReportFile = "report";
    internal const string GoFile = "go";
    internal const string ReadyFile = "ready";

    [TestMethod]
    [Timeout(300_000)]
    [DataRow("return")]
    [DataRow("unhandled")]
    [DataRow("killed")]
    public async Task HostEndLeavesNoReadySc2(string ending)
    {
        using var live = LiveSc2.Begin();
        using var child = ChildRun.Start(ending, "ready");

        // The host, the two SC2 and the control process.
        var ids = await child.ReadReportAsync(4);
        using var host = Process.GetProcessById(ids[0]);
        _ = host.SafeHandle;
        var first = live.Hold(ids[1]);
        var second = live.Hold(ids[2]);
        using var control = Process.GetProcessById(ids[3]);
        _ = control.SafeHandle;
        try
        {
            child.Go();
            if (ending == "killed")
            {
                host.Kill();
            }

            await child.WaitForHostAsync(host);
            var clock = Stopwatch.StartNew();
            var firstEnded = first.WaitForExit(5000);
            var secondEnded = second.WaitForExit((int)Math.Max(0, 5000 - clock.ElapsedMilliseconds));

            Assert.IsTrue(firstEnded, child.Output);
            Assert.IsTrue(secondEnded, child.Output);
            Assert.IsFalse(control.HasExited, "The environment ends child processes on its own.");
        }
        finally
        {
            control.Kill();
        }
    }

    [TestMethod]
    [Timeout(300_000)]
    [DataRow("killed")]
    [DataRow("unhandled")]
    public async Task HostDeathBeforeReadyLeavesNoSc2(string ending)
    {
        using var live = LiveSc2.Begin();
        using var child = ChildRun.Start(ending, "launching");

        var ids = await child.ReadReportAsync(1);
        using var host = Process.GetProcessById(ids[0]);
        _ = host.SafeHandle;
        var sc2 = await live.HoldStartingProcessAsync(child.Exited);
        if (ending == "killed")
        {
            await Task.Delay(TimeSpan.FromSeconds(2));
            host.Kill();
        }

        await child.WaitForHostAsync(host);
        var readyBeforeDeath = child.Exists(ReadyFile);
        var ended = sc2.WaitForExit(5000);

        Assert.IsFalse(readyBeforeDeath, "SC2 was ready before the host died.");
        Assert.IsTrue(ended, child.Output);
    }

    /// <summary>A <c>dotnet test</c> run of <see cref="Sc2LiveHostChild"/>.</summary>
    private sealed class ChildRun : IDisposable
    {
        private readonly Process _process;
        private readonly string _folder;
        private readonly StringBuilder _output = new();

        private ChildRun(Process process, string folder)
        {
            _process = process;
            _folder = folder;
            process.OutputDataReceived += Collect;
            process.ErrorDataReceived += Collect;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            Exited = ExitedAsync(process);
        }

        public Task Exited { get; }

        public string Output
        {
            get
            {
                lock (_output)
                {
                    return _output.ToString();
                }
            }
        }

        public static ChildRun Start(string ending, string phase)
        {
            var folder = Directory.CreateTempSubdirectory("sc2-host-").FullName;
            var start = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                ArgumentList =
                {
                    "test",
                    typeof(Sc2LiveHostTests).Assembly.Location,
                    "--filter",
                    $"FullyQualifiedName={typeof(Sc2LiveHostChild).FullName}.{nameof(Sc2LiveHostChild.Run)}",
                },
                Environment =
                {
                    [EndingVariable] = ending,
                    [PhaseVariable] = phase,
                    [FolderVariable] = folder,
                },
            };
            return new ChildRun(Process.Start(start)!, folder);
        }

        public bool Exists(string name) => File.Exists(Path.Combine(_folder, name));

        public void Go() => File.WriteAllText(Path.Combine(_folder, GoFile), "");

        public async Task<int[]> ReadReportAsync(int count)
        {
            var file = Path.Combine(_folder, ReportFile);
            while (!File.Exists(file))
            {
                Assert.IsFalse(_process.HasExited, $"The child run ended early.\n{Output}");
                await Task.Delay(50);
            }

            var ids = (await File.ReadAllTextAsync(file)).Split(' ').Select(int.Parse).ToArray();
            Assert.HasCount(count, ids);
            return ids;
        }

        public async Task WaitForHostAsync(Process host)
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(120));
            await host.WaitForExitAsync(limit.Token);
        }

        public void Dispose()
        {
            // The run ends on its own shortly after its test host. Kill only what is left of it.
            if (!_process.WaitForExit(60_000))
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(10_000);
            }

            _process.Dispose();
            Directory.Delete(_folder, recursive: true);
        }

        // Process.WaitForExitAsync would also wait for the output pipes, which the control process inherits.
        private static Task ExitedAsync(Process process)
        {
            var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            process.Exited += (_, _) => exited.TrySetResult();
            process.EnableRaisingEvents = true;
            return exited.Task;
        }

        private void Collect(object sender, DataReceivedEventArgs line)
        {
            lock (_output)
            {
                _output.AppendLine(line.Data);
            }
        }
    }
}

/// <summary>The program of <see cref="Sc2LiveHostTests"/>. It runs only in the child test run.</summary>
[TestClass]
[DoNotParallelize]
public class Sc2LiveHostChild
{
    [TestMethod]
    [Timeout(300_000)]
    public async Task Run()
    {
        var ending = Environment.GetEnvironmentVariable(Sc2LiveHostTests.EndingVariable);
        if (ending is null)
        {
            Assert.Inconclusive("Runs only as the child of Sc2LiveHostTests.");
        }

        LiveSc2.RequireLiveTests();
        var folder = Environment.GetEnvironmentVariable(Sc2LiveHostTests.FolderVariable)!;
        if (Environment.GetEnvironmentVariable(Sc2LiveHostTests.PhaseVariable) == "ready")
        {
            await LaunchTwoAndEndAsync(folder, ending);
        }
        else
        {
            await DieWhileLaunchingAsync(folder, ending);
        }
    }

    private static async Task LaunchTwoAndEndAsync(string folder, string ending)
    {
        var first = await Sc2Process.StartAsync();
        var second = await Sc2Process.StartAsync();
        var control = Process.Start(new ProcessStartInfo("ping.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            ArgumentList = { "-n", "120", "127.0.0.1" },
        })!;
        Report(folder, $"{Environment.ProcessId} {first.ProcessId} {second.ProcessId} {control.Id}");

        var clock = Stopwatch.StartNew();
        while (!File.Exists(Path.Combine(folder, Sc2LiveHostTests.GoFile)) && clock.Elapsed < TimeSpan.FromMinutes(1))
        {
            await Task.Delay(50);
        }

        await EndAsync(ending);
    }

    private static async Task DieWhileLaunchingAsync(string folder, string ending)
    {
        Report(folder, $"{Environment.ProcessId}");
        var launch = Sc2Process.StartAsync();
        _ = launch.ContinueWith(
            _ => File.WriteAllText(Path.Combine(folder, Sc2LiveHostTests.ReadyFile), ""),
            TaskContinuationOptions.OnlyOnRanToCompletion);

        while (LiveSc2.RunningProcessIds().Count == 0 && !launch.IsCompleted)
        {
            await Task.Delay(50);
        }

        await Task.Delay(TimeSpan.FromSeconds(2));
        await EndAsync(ending);
    }

    private static async Task EndAsync(string ending)
    {
        switch (ending)
        {
            case "return":
                return;
            case "unhandled":
                new Thread(() => throw new InvalidOperationException("The child ends with an unhandled error.")).Start();
                break;
        }

        // The unhandled error or the parent's kill ends the process during this wait.
        await Task.Delay(TimeSpan.FromMinutes(3));
    }

    // Written under another name first so that the parent never reads half of it.
    private static void Report(string folder, string text)
    {
        var temporary = Path.Combine(folder, Sc2LiveHostTests.ReportFile + ".tmp");
        File.WriteAllText(temporary, text);
        File.Move(temporary, Path.Combine(folder, Sc2LiveHostTests.ReportFile));
    }
}
