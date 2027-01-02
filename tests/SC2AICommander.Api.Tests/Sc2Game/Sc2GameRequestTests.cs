using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2GameRequestTests
{
    private const string Map = "Ladder/Somewhere.SC2Map";

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(
        Race.Zerg, Race.Protoss, Difficulty.Hard, AIBuild.Air, false,
        DisplayName = "(1) step mode")]
    [DataRow(
        Race.Random, Race.Random, Difficulty.CheatInsane, AIBuild.Rush, true,
        DisplayName = "(2) realtime")]
    public async Task ComputerGameRequestsCarryTheSettings(
        Race race, Race opponentRace, Difficulty difficulty, AIBuild build, bool realtime)
    {
        using var server = new FakeGameServer();
        server.OnRequest = request =>
        {
            var response = server.ResponseTo(request);
            if (response.JoinGame is { } joined)
            {
                joined.PlayerId = 2;
            }

            return request.Connection.SendAsync(response);
        };
        using var client = await server.ConnectAsync();

        var game = await Sc2Game.CreateAgainstComputerAsync(
            client,
            new() { MapPath = Map, Realtime = realtime },
            new() { Race = race },
            new() { Race = opponentRace, Difficulty = difficulty, Build = build });

        Assert.HasCount(3, server.Requests);
        var create = server.Requests[1].Message.CreateGame;
        var expected = new RequestCreateGame
        {
            LocalMap = new LocalMap { MapPath = Map },
            PlayerSetup =
            {
                new PlayerSetup { Type = PlayerType.Participant },
                new PlayerSetup
                {
                    Type = PlayerType.Computer, Race = opponentRace, Difficulty = difficulty, AiBuild = build,
                },
            },
            Realtime = realtime,
        };
        CollectionAssert.AreEqual(expected.ToByteArray(), create.ToByteArray(), create.ToString());
        Assert.AreEqual(race, server.Requests[2].Message.JoinGame.Race);
        AssertJoinOptions(server.Requests[2].Message.JoinGame);
        Assert.AreEqual(2u, game.PlayerId);
        Assert.AreSame(client, game.Client);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task BuildDefaultsToRandomBuild()
    {
        using var server = new FakeGameServer();
        using var client = await server.ConnectAsync();

        await Sc2Game.CreateAgainstComputerAsync(
            client,
            new() { MapPath = Map },
            new() { Race = Race.Terran },
            new() { Race = Race.Zerg, Difficulty = Difficulty.Easy });

        var computer = server.Requests[1].Message.CreateGame.PlayerSetup[1];
        Assert.AreEqual(PlayerType.Computer, computer.Type);
        Assert.IsTrue(computer.HasAiBuild);
        Assert.AreEqual(AIBuild.RandomBuild, computer.AiBuild);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false, DisplayName = "(1) step mode")]
    [DataRow(true, DisplayName = "(2) realtime")]
    public async Task LadderJoinSendsOnlyTheJoin(bool realtime)
    {
        using var server = new FakeGameServer();
        using var client = await server.ConnectAsync();
        var arguments = Sc2LadderArguments.Parse(
        [
            "--GamePort", $"{server.Api.Port}", "--StartPort", "5690", "--LadderServer", "127.0.0.1",
            .. realtime ? new[] { "--RealTime" } : [],
        ]);

        await Sc2Game.JoinLadderAsync(client, arguments, new() { Race = Race.Zerg });
        await Task.Delay(500);

        Assert.HasCount(2, server.Requests);
        Assert.AreEqual(Request.RequestOneofCase.Ping, server.Requests[0].Message.RequestCase);
        var join = server.Requests[1].Message.JoinGame;
        var expected = new RequestJoinGame
        {
            Race = Race.Zerg,
            Options = new InterfaceOptions { Raw = true, Score = true, ShowCloaked = true, ShowBurrowedShadows = true },
            ServerPorts = new PortSet { GamePort = 5692, BasePort = 5693 },
            ClientPorts = { new PortSet { GamePort = 5694, BasePort = 5695 } },
        };
        CollectionAssert.AreEqual(expected.ToByteArray(), join.ToByteArray(), join.ToString());
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task BotMatchCreatesOnceAndJoinsBothWithTheSamePorts()
    {
        using var firstServer = new FakeGameServer();
        using var secondServer = new FakeGameServer();
        var firstJoin = HoldJoin(firstServer);
        var secondJoin = HoldJoin(secondServer);
        using var firstClient = await firstServer.ConnectAsync();
        using var secondClient = await secondServer.ConnectAsync();

        var creating = Sc2Game.CreateBotMatchAsync(
            firstClient,
            secondClient,
            new() { MapPath = Map },
            new() { Race = Race.Zerg },
            new() { Race = Race.Protoss });
        var held = await Task.WhenAll(firstJoin, secondJoin).WaitAsync(TimeSpan.FromSeconds(30));
        await firstServer.AnswerAsync(held[0]);
        await secondServer.AnswerAsync(held[1]);
        var (first, second) = await creating;

        Assert.HasCount(3, firstServer.Requests);
        Assert.HasCount(2, secondServer.Requests);
        CollectionAssert.AreEqual(
            new[] { PlayerType.Participant, PlayerType.Participant },
            firstServer.Requests[1].Message.CreateGame.PlayerSetup.Select(setup => setup.Type).ToArray());
        var joinOfFirst = held[0].Message.JoinGame;
        var joinOfSecond = held[1].Message.JoinGame;
        Assert.AreEqual(joinOfFirst.ServerPorts, joinOfSecond.ServerPorts);
        Assert.HasCount(1, joinOfFirst.ClientPorts);
        CollectionAssert.AreEqual(joinOfFirst.ClientPorts.ToArray(), joinOfSecond.ClientPorts.ToArray());
        Assert.AreEqual(Race.Zerg, joinOfFirst.Race);
        Assert.AreEqual(Race.Protoss, joinOfSecond.Race);
        AssertJoinOptions(joinOfFirst);
        AssertJoinOptions(joinOfSecond);
        Assert.AreSame(firstClient, first.Client);
        Assert.AreSame(secondClient, second.Client);
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task GamesCreatedTogetherUseDistinctPorts()
    {
        const int Games = 10;
        var servers = Enumerable.Range(0, Games * 2).Select(_ => new FakeGameServer()).ToArray();
        var clients = new List<Sc2Client>();
        try
        {
            var joins = servers.Select(HoldJoin).ToArray();
            foreach (var server in servers)
            {
                clients.Add(await server.ConnectAsync());
            }

            var creating = Enumerable.Range(0, Games)
                .Select(game => Sc2Game.CreateBotMatchAsync(
                    clients[game * 2],
                    clients[(game * 2) + 1],
                    new() { MapPath = Map },
                    new() { Race = Race.Terran },
                    new() { Race = Race.Terran }))
                .ToArray();
            var held = await Task.WhenAll(joins).WaitAsync(TimeSpan.FromSeconds(30));

            var ports = Enumerable.Range(0, Games)
                .Select(game => held[game * 2].Message.JoinGame)
                .Select(join => new[]
                {
                    join.ServerPorts.GamePort, join.ServerPorts.BasePort,
                    join.ClientPorts.Single().GamePort, join.ClientPorts.Single().BasePort,
                })
                .ToArray();
            var all = ports.SelectMany(game => game).ToHashSet();
            Assert.HasCount(Games * 4, all);

            var free = GamePortsTests.FreePorts(4, all);
            var candidates = new Queue<int>([.. ports[0], .. free]);
            using (var picked = GamePorts.Reserve(candidates.Dequeue))
            {
                CollectionAssert.AreEqual(free, GamePortsTests.PortsOf(picked));
            }

            for (var i = 0; i < held.Length; i++)
            {
                await servers[i].AnswerAsync(held[i]);
            }

            await Task.WhenAll(creating);
        }
        finally
        {
            clients.ForEach(client => client.Dispose());
            foreach (var server in servers)
            {
                server.Dispose();
            }
        }
    }

    // Raw, score, cloaked and burrowed units, and nothing else.
    private static void AssertJoinOptions(RequestJoinGame join)
    {
        var expected = new InterfaceOptions
        {
            Raw = true, Score = true, ShowCloaked = true, ShowBurrowedShadows = true,
        };
        CollectionAssert.AreEqual(expected.ToByteArray(), join.Options.ToByteArray(), join.ToString());
    }

    // The join is not answered, and the task gives it to the test.
    private static Task<FakeRequest> HoldJoin(FakeGameServer server)
    {
        var received = new TaskCompletionSource<FakeRequest>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.OnRequest = request =>
        {
            if (request.Message.RequestCase != Request.RequestOneofCase.JoinGame)
            {
                return server.AnswerAsync(request);
            }

            received.SetResult(request);
            return Task.CompletedTask;
        };
        return received.Task;
    }
}
