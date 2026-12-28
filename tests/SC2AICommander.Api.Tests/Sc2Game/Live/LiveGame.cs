using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Google.Protobuf;
using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;

namespace SC2AICommander.Api.Tests;

/// <summary>A request the client of a test has sent, as its log tells it.</summary>
/// <param name="Head">The record before the contents of the request and the response.</param>
/// <param name="Response">Null when the request ended without one.</param>
internal sealed record SentRequest(string Head, Request Request, Response? Response);

/// <summary>Collects the requests one client sends. Its client records with the contents.</summary>
internal sealed class SentRequests
{
    private const string RequestMarker = " requestContent=";
    private const string ResponseMarker = " responseContent=";

    private readonly Lock _gate = new();
    private readonly List<SentRequest> _requests = [];

    /// <summary>The number of requests so far, to look later at only the ones after it.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _requests.Count;
            }
        }
    }

    public void Add(string line)
    {
        var requestAt = line.IndexOf(RequestMarker, StringComparison.Ordinal);
        var responseAt = line.IndexOf(ResponseMarker, requestAt, StringComparison.Ordinal);
        var requestText = responseAt < 0
            ? line[(requestAt + RequestMarker.Length)..]
            : line[(requestAt + RequestMarker.Length)..responseAt];
        var response = responseAt < 0
            ? null
            : JsonParser.Default.Parse<Response>(line[(responseAt + ResponseMarker.Length)..]);
        DropWhatNoTestReads(response?.Observation?.Observation);
        var sent = new SentRequest(line[..requestAt], JsonParser.Default.Parse<Request>(requestText), response);
        lock (_gate)
        {
            _requests.Add(sent);
        }
    }

    public IReadOnlyList<SentRequest> Since(int count)
    {
        lock (_gate)
        {
            return _requests[count..];
        }
    }

    public IReadOnlyList<SentRequest> Of(RequestCase kind, int since = 0) =>
        [.. Since(since).Where(sent => sent.Request.RequestCase == kind)];

    /// <summary>The observations that were answered, in the order they came.</summary>
    public IReadOnlyList<ResponseObservation> Observations(int since = 0) =>
        [.. Of(RequestCase.Observation, since).Where(sent => sent.Response is not null)
            .Select(sent => sent.Response!.Observation)];

    // A realtime advance observes so often that the map and the units would take gigabytes.
    private static void DropWhatNoTestReads(Observation? observation)
    {
        if (observation is null)
        {
            return;
        }

        observation.Score = null;
        observation.PlayerCommon = null;
        observation.Abilities.Clear();
        if (observation.RawData is { } raw)
        {
            raw.MapState = null;
            raw.Player = null;
            raw.Units.Clear();
            raw.Effects.Clear();
            raw.Radar.Clear();
        }
    }
}

/// <summary>One SC2 of a test with the client that plays on it.</summary>
internal sealed class LivePlayer : IDisposable
{
    private LivePlayer(Sc2Process sc2, Sc2Relay? relay, Sc2Client client, SentRequests sent)
    {
        Sc2 = sc2;
        Relay = relay;
        Client = client;
        Sent = sent;
    }

    public Sc2Process Sc2 { get; }

    /// <summary>What the client is connected through, or null when it is connected to SC2 itself.</summary>
    public Sc2Relay? Relay { get; }

    public Sc2Client Client { get; }

    public SentRequests Sent { get; }

    /// <summary>The port the client is connected to.</summary>
    public int Port => Relay?.Port ?? Sc2.Port;

    public static async Task<LivePlayer> StartAsync(LiveSc2 live, bool relayed = false, TimeSpan? timeout = null) =>
        await ConnectAsync(await live.StartAsync(), relayed, timeout);

    public static async Task<LivePlayer> ConnectAsync(Sc2Process sc2, bool relayed = false, TimeSpan? timeout = null)
    {
        var relay = relayed ? await Sc2Relay.StartAsync(sc2.Port) : null;
        var sent = new SentRequests();
        var options = new Sc2ClientOptions { Log = sent.Add, LogContent = true };
        if (timeout is { } limit)
        {
            options = options with { Timeout = limit };
        }

        var client = await Sc2Client.ConnectAsync("127.0.0.1", relay?.Port ?? sc2.Port, options);
        return new LivePlayer(sc2, relay, client, sent);
    }

    public void Dispose()
    {
        Client.Dispose();
        Relay?.Dispose();
    }
}

/// <summary>What the tests with a real SC2 do to set up a game and to move it.</summary>
internal static class LiveGame
{
    public static string Map { get; } =
        Path.Combine(AppContext.BaseDirectory, "TestData", "Maps", "AcropolisLE.SC2Map");

    public static Sc2ComputerOpponent VeryEasy { get; } =
        new() { Race = Race.Terran, Difficulty = Difficulty.VeryEasy };

    /// <param name="stepSize">Null leaves the default of the options.</param>
    public static Sc2PlayerOptions Player(int? stepSize = null, Race race = Race.Terran) =>
        stepSize is { } size ? new() { Race = race, StepSize = size } : new() { Race = race };

    public static Task<Sc2Game> CreateAsync(
        LivePlayer player,
        bool realtime = false,
        int? stepSize = null,
        string? map = null,
        CancellationToken cancellationToken = default) =>
        Sc2Game.CreateAgainstComputerAsync(
            player.Client,
            new() { MapPath = map ?? Map, Realtime = realtime },
            Player(stepSize),
            VeryEasy,
            cancellationToken);

    public static Task<(Sc2Game First, Sc2Game Second)> CreateBotMatchAsync(
        LivePlayer first,
        LivePlayer second,
        bool realtime = false,
        TimeSpan? opponentTimeout = null,
        CancellationToken cancellationToken = default) =>
        Sc2Game.CreateBotMatchAsync(
            first.Client,
            second.Client,
            new() { MapPath = Map, Realtime = realtime },
            Player(),
            Player(),
            opponentTimeout,
            cancellationToken);

    /// <summary>Creates a game for two players on an SC2 nobody is connected to, as a ladder does.</summary>
    public static async Task CreateLadderGameAsync(int sc2Port, bool realtime = false)
    {
        using var connection = await LiveConnection.ConnectAsync(sc2Port);
        var created = await connection.SendAsync(new Request
        {
            CreateGame = new RequestCreateGame
            {
                LocalMap = new LocalMap { MapPath = Map },
                PlayerSetup =
                {
                    new PlayerSetup { Type = PlayerType.Participant },
                    new PlayerSetup { Type = PlayerType.Participant },
                },
                Realtime = realtime,
            },
        });
        Assert.IsFalse(created.CreateGame.HasError, created.ToString());
        await connection.CloseAsync();
    }

    /// <summary>A start port whose game ports are free on <c>127.0.0.1</c> for TCP and for UDP.</summary>
    public static int FreeStartPort()
    {
        while (true)
        {
            var start = Random.Shared.Next(20_000, 60_000);
            if (Enumerable.Range(start + 2, 4).All(IsFree))
            {
                return start;
            }
        }
    }

    public static Task<Sc2Game> JoinLadderAsync(
        LivePlayer player,
        int startPort,
        bool realtime = false,
        int? stepSize = null,
        TimeSpan? opponentTimeout = null,
        CancellationToken cancellationToken = default)
    {
        List<string> args =
        [
            "--GamePort", player.Port.ToString(CultureInfo.InvariantCulture),
            "--StartPort", startPort.ToString(CultureInfo.InvariantCulture),
            "--LadderServer", "127.0.0.1",
        ];
        if (realtime)
        {
            args.Add("--RealTime");
        }

        return Sc2Game.JoinLadderAsync(
            player.Client, Sc2LadderArguments.Parse(args), Player(stepSize), opponentTimeout, cancellationToken);
    }

    /// <summary>Joins both sides of a game made with <see cref="CreateLadderGameAsync"/>.</summary>
    public static async Task<(Sc2Game First, Sc2Game Second)> JoinLadderGameAsync(
        LivePlayer first, LivePlayer second, bool realtime = false, TimeSpan? opponentTimeout = null)
    {
        var startPort = FreeStartPort();
        var games = await Task.WhenAll(
            JoinLadderAsync(first, startPort, realtime, opponentTimeout: opponentTimeout),
            JoinLadderAsync(second, startPort, realtime, opponentTimeout: opponentTimeout));
        return (games[0], games[1]);
    }

    public static async Task<ResponseObservation> ObserveAsync(Sc2Client client) =>
        (await client.SendAsync(new Request { Observation = new RequestObservation() })).Observation;

    public static async Task<IReadOnlyList<Unit>> OwnUnitsAsync(Sc2Client client) =>
        [.. (await ObserveAsync(client)).Observation.RawData.Units.Where(unit => unit.Alliance == Alliance.Self)];

    public static async Task DebugAsync(Sc2Client client, DebugCommand command) =>
        await client.SendAsync(new Request { Debug = new RequestDebug { Debug = { command } } });

    public static Task KillAsync(Sc2Client client, IEnumerable<ulong> tags) =>
        DebugAsync(client, new DebugCommand { KillUnit = new DebugKillUnit { Tag = { tags } } });

    public static async Task KillOwnUnitsAsync(Sc2Client client) =>
        await KillAsync(client, (await OwnUnitsAsync(client)).Select(unit => unit.Tag));

    /// <summary>Removes the units of both sides with one command of the first.</summary>
    public static async Task KillBothAsync(Sc2Client first, Sc2Client second)
    {
        var tags = (await OwnUnitsAsync(first)).Concat(await OwnUnitsAsync(second)).Select(unit => unit.Tag).ToList();
        await KillAsync(first, tags);
    }

    public static async Task<Response> ActAsync(Sc2Client client, SC2APIProtocol.Action action) =>
        await client.SendAsync(new Request { Action = new RequestAction { Actions = { action } } });

    public static Task<Response> ChatAsync(Sc2Client client, string message) =>
        ActAsync(client, new SC2APIProtocol.Action
        {
            ActionChat = new ActionChat { Channel = ActionChat.Types.Channel.Broadcast, Message = message },
        });

    /// <summary>Advances until the game has its results and returns the last observation.</summary>
    public static async Task<ResponseObservation> PlayToResultsAsync(Sc2Game game)
    {
        ResponseObservation observation;
        do
        {
            observation = await game.AdvanceAsync();
        }
        while (game.Results is null);

        return observation;
    }

    /// <summary>Advances the game the number of times and returns the loop of every observation.</summary>
    public static async Task<IReadOnlyList<uint>> AdvanceAsync(Sc2Game game, int times)
    {
        var loops = new List<uint>();
        for (var i = 0; i < times; i++)
        {
            loops.Add((await game.AdvanceAsync()).Observation.GameLoop);
        }

        return loops;
    }

    // The two sides of a match are never waited for in turns: a step waits for the other side to step.
    public static Task AdvanceBothAsync(Sc2Game first, Sc2Game second, int times) =>
        Task.WhenAll(AdvanceAsync(first, times), AdvanceAsync(second, times));

    public static Task PlayBothToResultsAsync(Sc2Game first, Sc2Game second) =>
        Task.WhenAll(PlayToResultsAsync(first), PlayToResultsAsync(second));

    /// <summary>
    /// Advances a realtime game once and checks that the observation is the first one, of those made while waiting,
    /// that is the step size past the loop before. An observation with the results is not checked.
    /// </summary>
    public static async Task<uint> AdvanceInRealtimeAsync(
        Sc2Game game, LivePlayer player, uint previousLoop, uint stepSize)
    {
        var mark = player.Sent.Count;
        var observation = await game.AdvanceAsync();
        var loop = observation.Observation.GameLoop;
        if (observation.PlayerResult.Count == 0)
        {
            Assert.AreEqual(FirstLoopAtLeast(player.Sent.Observations(mark), previousLoop + stepSize), loop);
        }

        Assert.IsEmpty(player.Sent.Of(RequestCase.Step));
        return loop;
    }

    public static uint FirstLoopAtLeast(IEnumerable<ResponseObservation> observations, uint loop) =>
        observations.First(observation => observation.Observation.GameLoop >= loop).Observation.GameLoop;

    public static IEnumerable<(uint PlayerId, Result Result)> Pairs(IEnumerable<PlayerResult> results) =>
        results.Select(result => (result.PlayerId, result.Result)).Order();

    public static async Task<TimeSpan> MeasureAsync(Func<Task> call)
    {
        var clock = Stopwatch.StartNew();
        await call();
        return clock.Elapsed;
    }

    private static bool IsFree(int port)
    {
        using var tcp = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        using var udp = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            tcp.Bind(new IPEndPoint(IPAddress.Loopback, port));
            udp.Bind(new IPEndPoint(IPAddress.Loopback, port));
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}

/// <summary>A new folder for the files of one test.</summary>
internal sealed class TempFolder : IDisposable
{
    // A process that has just ended can still hold its files.
    private static readonly TimeSpan ReleaseWait = TimeSpan.FromSeconds(10);

    public string FullName { get; } = Directory.CreateTempSubdirectory("sc2game-").FullName;

    public string Of(params string[] parts) => Path.Combine([FullName, .. parts]);

    public void Dispose()
    {
        var clock = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                Directory.Delete(FullName, recursive: true);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (clock.Elapsed >= ReleaseWait)
                {
                    // Not thrown, so that it does not take the place of the failure of the test.
                    Console.WriteLine($"Left behind {FullName}: {e.Message}");
                    return;
                }
            }

            Thread.Sleep(100);
        }
    }
}

/// <summary>A folder in which the current user may make no file and no folder, until this is disposed.</summary>
[SupportedOSPlatform("windows")]
internal sealed class UnwritableFolder : IDisposable
{
    private readonly DirectoryInfo _folder;
    private readonly FileSystemAccessRule _rule;

    public UnwritableFolder(string path)
    {
        _folder = Directory.CreateDirectory(path);
        using var identity = WindowsIdentity.GetCurrent();
        _rule = new(
            identity.User!,
            FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories,
            AccessControlType.Deny);
        var security = _folder.GetAccessControl();
        security.AddAccessRule(_rule);
        _folder.SetAccessControl(security);
    }

    public void Dispose()
    {
        var security = _folder.GetAccessControl();
        security.RemoveAccessRule(_rule);
        _folder.SetAccessControl(security);
    }
}
