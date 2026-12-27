using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

/// <summary>
/// The real SC2 instances one test works with. Tests use it only when <c>SC2_LIVE_TESTS</c> is <c>1</c>, and it
/// ends only the processes the test registered.
/// </summary>
internal sealed class LiveSc2 : IDisposable
{
    private const string ProcessName = "SC2_x64";

    private readonly List<Process> _processes = [];

    private LiveSc2()
    {
    }

    public static void RequireLiveTests()
    {
        if (Environment.GetEnvironmentVariable("SC2_LIVE_TESTS") != "1")
        {
            Assert.Inconclusive("Set SC2_LIVE_TESTS=1 to run the tests that launch SC2.");
        }
    }

    public static LiveSc2 Begin()
    {
        RequireLiveTests();
        Assert.IsEmpty(RunningProcessIds(), "SC2 is already running.");
        return new LiveSc2();
    }

    public static IReadOnlyList<int> RunningProcessIds()
    {
        var processes = Process.GetProcessesByName(ProcessName);
        var ids = processes.Select(process => process.Id).ToList();
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return ids;
    }

    /// <summary>A handle on a process of this test, taken while it runs so its exit can be read later.</summary>
    public Process Hold(int processId)
    {
        var process = Process.GetProcessById(processId);
        _ = process.SafeHandle;
        lock (_processes)
        {
            _processes.Add(process);
        }

        return process;
    }

    public async Task<Sc2Process> StartAsync(Sc2LaunchOptions? options = null)
    {
        var sc2 = await Sc2Process.StartAsync(options);
        Hold(sc2.ProcessId);
        return sc2;
    }

    /// <summary>Waits until a launch that is still running has started its SC2, and holds it.</summary>
    /// <param name="known">The processes that are not the one waited for.</param>
    public async Task<Process> HoldStartingProcessAsync(Task launch, params int[] known)
    {
        while (true)
        {
            var started = RunningProcessIds().Except(known).ToList();
            if (started.Count > 0)
            {
                return Hold(started[0]);
            }

            Assert.IsFalse(launch.IsCompleted, $"The launch ended without a visible SC2: {launch.Exception}");
            await Task.Delay(50);
        }
    }

    public static string DocumentsFolder => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    /// <summary>The executable <c>ExecuteInfo.txt</c> names.</summary>
    public static string ExecuteInfoExecutable()
    {
        var file = Path.Combine(DocumentsFolder, "StarCraft II", "ExecuteInfo.txt");
        var line = File.ReadAllLines(file).Single(l => l.StartsWith("executable = ", StringComparison.Ordinal));
        return line["executable = ".Length..].TrimEnd('\0', ' ');
    }

    public static string InstallFolder()
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(ExecuteInfoExecutable())!);
        while (!folder.Name.Equals("Versions", StringComparison.OrdinalIgnoreCase))
        {
            folder = folder.Parent!;
        }

        return folder.Parent!.FullName;
    }

    public static IReadOnlyList<TcpListenerRow> Listeners() => NativeMethods.ReadTcpListeners();

    public static int ListenerOwner(int port) =>
        Listeners().Single(row => row.Port == port && row.Address.Equals(IPAddress.Loopback)).ProcessId;

    public static SC2Window Window(Process process)
    {
        process.Refresh();
        var window = process.MainWindowHandle;
        Assert.AreNotEqual(IntPtr.Zero, window, "SC2 has no window.");
        Assert.IsTrue(GetWindowRect(window, out var bounds));
        const int Style = -16;
        const long Caption = 0x00C00000;
        return new SC2Window(
            IsWindowVisible(window),
            (GetWindowLongPtr(window, Style) & Caption) == Caption,
            bounds,
            GetSystemMetrics(0),
            GetSystemMetrics(1));
    }

    public void Dispose()
    {
        foreach (var process in _processes)
        {
            process.Kill();
            process.WaitForExit();
            process.Dispose();
        }
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern long GetWindowLongPtr(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out WindowBounds bounds);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}

[StructLayout(LayoutKind.Sequential)]
internal struct WindowBounds
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

internal sealed record SC2Window(bool Visible, bool HasCaption, WindowBounds Bounds, int ScreenWidth, int ScreenHeight)
{
    public bool CoversScreen =>
        Bounds.Left <= 0 && Bounds.Top <= 0 && Bounds.Right >= ScreenWidth && Bounds.Bottom >= ScreenHeight;
}

/// <summary>A direct API connection of a test, to stand in for the caller's own client.</summary>
internal sealed class LiveConnection : IDisposable
{
    private readonly ClientWebSocket _socket = new();

    private LiveConnection()
    {
    }

    public static async Task<LiveConnection> ConnectAsync(int port)
    {
        var connection = new LiveConnection();
        connection._socket.Options.Proxy = null;
        await connection._socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/sc2api"), CancellationToken.None);
        return connection;
    }

    public async Task<Response> SendAsync(Request request)
    {
        await _socket.SendAsync(
            request.ToByteArray(), WebSocketMessageType.Binary, endOfMessage: true, CancellationToken.None);
        using var message = new MemoryStream();
        var buffer = new byte[65536];
        ValueWebSocketReceiveResult received;
        do
        {
            received = await _socket.ReceiveAsync(buffer.AsMemory(), CancellationToken.None);
            Assert.AreNotEqual(WebSocketMessageType.Close, received.MessageType);
            message.Write(buffer, 0, received.Count);
        }
        while (!received.EndOfMessage);

        return Response.Parser.ParseFrom(message.ToArray());
    }

    public async Task<ResponsePing> PingAsync()
    {
        var response = await SendAsync(new Request { Ping = new RequestPing() });
        Assert.AreEqual(Response.ResponseOneofCase.Ping, response.ResponseCase);
        return response.Ping;
    }

    /// <summary>Connects, pings once and closes.</summary>
    public static async Task<ResponsePing> PingOnceAsync(int port)
    {
        using var connection = await ConnectAsync(port);
        var ping = await connection.PingAsync();
        await connection.CloseAsync();
        return ping;
    }

    public async Task QuitAsync()
    {
        var response = await SendAsync(new Request { Quit = new RequestQuit() });
        Assert.AreEqual(Response.ResponseOneofCase.Quit, response.ResponseCase);
    }

    public async Task CreateAndJoinGameAsync()
    {
        var map = Path.Combine(AppContext.BaseDirectory, "TestData", "Maps", "AcropolisLE.SC2Map");
        var created = await SendAsync(new Request
        {
            CreateGame = new RequestCreateGame
            {
                LocalMap = new LocalMap { MapPath = map },
                PlayerSetup =
                {
                    new PlayerSetup { Type = PlayerType.Participant },
                    new PlayerSetup { Type = PlayerType.Computer, Race = Race.Terran, Difficulty = Difficulty.VeryEasy },
                },
            },
        });
        Assert.IsFalse(created.CreateGame.HasError, created.ToString());

        var joined = await SendAsync(new Request
        {
            JoinGame = new RequestJoinGame { Race = Race.Terran, Options = new InterfaceOptions { Raw = true } },
        });
        Assert.IsFalse(joined.JoinGame.HasError, joined.ToString());
        Assert.AreEqual(Status.InGame, joined.Status);
    }

    /// <summary>Closes this side. SC2 does not finish the closing handshake.</summary>
    public async Task CloseAsync()
    {
        await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        _socket.Dispose();
    }

    public void Dispose() => _socket.Dispose();
}
