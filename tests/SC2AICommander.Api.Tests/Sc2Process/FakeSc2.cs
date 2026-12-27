using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

/// <summary>
/// A temporary SC2 install folder whose <c>SC2_x64.exe</c> is a small program that only logs that it started,
/// then exits or stays alive as the mode file next to it says.
/// </summary>
internal sealed class FakeSc2 : IDisposable
{
    private const string Source = """
        using System;
        using System.Diagnostics;
        using System.IO;
        using System.Reflection;
        using System.Threading;

        static class Program
        {
            static int Main(string[] args)
            {
                var folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                var mode = File.ReadAllText(Path.Combine(folder, "fake-mode.txt")).Split(' ');
                File.AppendAllText(
                    Path.Combine(folder, "fake-log.txt"),
                    Process.GetCurrentProcess().Id + "|" + Directory.GetCurrentDirectory() + "|"
                        + string.Join(" ", args) + Environment.NewLine);
                if (mode[0] == "run")
                {
                    // Long enough for every test, and not forever if a test run dies.
                    Thread.Sleep(TimeSpan.FromMinutes(10));
                    return 1;
                }

                Thread.Sleep(int.Parse(mode[2]));
                return int.Parse(mode[1]);
            }
        }
        """;

    private static readonly Lazy<byte[]> Executable = new(Compile);

    private FakeSc2(string folder) => Folder = folder;

    public string Folder { get; }

    public static FakeSc2 Create(bool withSupport64 = true)
    {
        var fake = new FakeSc2(Directory.CreateTempSubdirectory("sc2-fake-").FullName);
        Directory.CreateDirectory(Path.Combine(fake.Folder, "Versions"));
        if (withSupport64)
        {
            Directory.CreateDirectory(Path.Combine(fake.Folder, "Support64"));
        }

        return fake;
    }

    public FakeSc2 AddExitingBuild(int build, int exitCode = 0, int delayMilliseconds = 0) =>
        AddBuild($"Base{build}", $"exit {exitCode} {delayMilliseconds}");

    public FakeSc2 AddRunningBuild(int build) => AddBuild($"Base{build}", "run");

    public FakeSc2 AddBuild(string folderName, string mode)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Folder, "Versions", folderName)).FullName;
        File.WriteAllBytes(Path.Combine(folder, "SC2_x64.exe"), Executable.Value);
        File.WriteAllText(Path.Combine(folder, "fake-mode.txt"), mode);
        return this;
    }

    public string ExecutablePath(int build) => Path.Combine(Folder, "Versions", $"Base{build}", "SC2_x64.exe");

    /// <summary>The lines the fake programs of this install wrote, one per start.</summary>
    public IReadOnlyList<string> Log(string folderName)
    {
        var file = Path.Combine(Folder, "Versions", folderName, "fake-log.txt");
        return File.Exists(file) ? File.ReadAllLines(file) : [];
    }

    public IReadOnlyList<string> Log(int build) => Log($"Base{build}");

    public bool AnyStarted() =>
        Directory.EnumerateFiles(Folder, "fake-log.txt", SearchOption.AllDirectories).Any();

    /// <summary>The process ID in the first log line of the build, or null before the fake has written it.</summary>
    public int? StartedProcessId(int build)
    {
        try
        {
            var lines = Log(build);
            return lines.Count == 0 ? null : int.Parse(lines[0].Split('|')[0]);
        }
        catch (IOException)
        {
            return null;
        }
    }

    public static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// Writes <c>StarCraft II/ExecuteInfo.txt</c> under a documents folder inside this temporary folder and
    /// returns the documents folder.
    /// </summary>
    public string WriteExecuteInfo(string content)
    {
        var documents = Path.Combine(Folder, "documents");
        Directory.CreateDirectory(Path.Combine(documents, "StarCraft II"));
        File.WriteAllText(Path.Combine(documents, "StarCraft II", "ExecuteInfo.txt"), content);
        return documents;
    }

    public static string ExecuteInfoLine(string executable, string lineEnd = "\n") =>
        $"executable = {executable}{lineEnd}\0";

    public void Dispose()
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Directory.Delete(Folder, recursive: true);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException && attempt < 20)
            {
                // The executable stays locked for a moment after its process ends.
                Thread.Sleep(100);
            }
        }
    }

    private static byte[] Compile()
    {
        var compiler = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            @"Microsoft.NET\Framework64\v4.0.30319\csc.exe");
        var folder = Directory.CreateTempSubdirectory("sc2-fake-build-").FullName;
        try
        {
            var source = Path.Combine(folder, "fake.cs");
            var output = Path.Combine(folder, "fake.exe");
            File.WriteAllText(source, Source);
            var start = new ProcessStartInfo(compiler)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                ArgumentList = { "/nologo", $"/out:{output}", source },
            };
            using var process = Process.Start(start)!;
            var messages = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.AreEqual(0, process.ExitCode, messages);
            return File.ReadAllBytes(output);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}

/// <summary>A program that is not SC2 but answers an API ping on a port.</summary>
internal sealed class ImpostorApiServer : IDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stop = new();

    public ImpostorApiServer(int port)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        _ = ServeAsync();
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
    }

    private async Task ServeAsync()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                await AnswerPingAsync(client.GetStream());
            }
        }
        catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException)
        {
        }
    }

    private async Task AnswerPingAsync(NetworkStream stream)
    {
        var request = new StringBuilder();
        var one = new byte[1];
        while (!request.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            await stream.ReadExactlyAsync(one, _stop.Token);
            request.Append((char)one[0]);
        }

        var key = request.ToString().Split("\r\n")
            .Single(l => l.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))
            .Split(':')[1].Trim();
        var accept = Convert.ToBase64String(
            SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        await stream.WriteAsync(
            Encoding.ASCII.GetBytes(
                "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
                    + $"Sec-WebSocket-Accept: {accept}\r\n\r\n"),
            _stop.Token);

        using var socket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true });
        await socket.ReceiveAsync(new byte[4096], _stop.Token);
        var response = new Response { Ping = new ResponsePing { BaseBuild = 100 } };
        await socket.SendAsync(response.ToByteArray(), WebSocketMessageType.Binary, true, _stop.Token);
        await socket.ReceiveAsync(new byte[4096], _stop.Token);
    }
}
