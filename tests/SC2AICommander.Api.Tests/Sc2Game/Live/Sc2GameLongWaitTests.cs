using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;

namespace SC2AICommander.Api.Tests;

/// <summary>Tests without SC2 that wait for minutes. They run when <c>SC2_LIVE_TESTS</c> is <c>1</c>.</summary>
[TestClass]
[DoNotParallelize]
public class Sc2GameLongWaitTests
{
    private static readonly Sc2GameSettings Settings = new() { MapPath = "Somewhere.SC2Map" };
    private static readonly Sc2PlayerOptions Player = new() { Race = Race.Terran };

    [TestMethod]
    [Timeout(180_000)]
    public async Task InfiniteOpponentTimeoutOutlivesTheDefaults()
    {
        LiveSc2.RequireLiveTests();

        var games = await Task.WhenAll(
            JoinBotMatchAsync(RequestCase.JoinGame),
            AdvanceBotMatchAsync(),
            JoinLadderAsync(RequestCase.JoinGame),
            AdvanceLadderAsync());

        Assert.HasCount(4, games);
        Assert.IsTrue(games.All(done => done));
    }

    private static async Task<bool> JoinBotMatchAsync(RequestCase late)
    {
        using var one = LateServer(late);
        using var two = LateServer(late);
        using var first = await ConnectAsync(one);
        using var second = await ConnectAsync(two);

        var (game, other) = await Sc2Game.CreateBotMatchAsync(
            first, second, Settings, Player, Player, Timeout.InfiniteTimeSpan);

        return game.PlayerId == 1 && other.PlayerId == 1;
    }

    private static async Task<bool> AdvanceBotMatchAsync()
    {
        using var one = LateServer(RequestCase.Step);
        using var two = LateServer(RequestCase.Step);
        using var first = await ConnectAsync(one);
        using var second = await ConnectAsync(two);
        var (game, _) = await Sc2Game.CreateBotMatchAsync(
            first, second, Settings, Player, Player, Timeout.InfiniteTimeSpan);

        var observation = await game.AdvanceAsync();

        return observation.Observation.GameLoop == 4;
    }

    private static async Task<bool> JoinLadderAsync(RequestCase late)
    {
        using var server = LateServer(late);
        using var client = await ConnectAsync(server);

        var game = await JoinAsync(client, server);

        return game.PlayerId == 1;
    }

    private static async Task<bool> AdvanceLadderAsync()
    {
        using var server = LateServer(RequestCase.Step);
        using var client = await ConnectAsync(server);
        var game = await JoinAsync(client, server);

        var observation = await game.AdvanceAsync();

        return observation.Observation.GameLoop == 4;
    }

    // Answers the requests of one kind after 125 seconds, which is past the time limit of a client and the default
    // opponent timeout of a bot match (120 seconds). A ladder game has no default limit.
    private static FakeGameServer LateServer(RequestCase late)
    {
        var server = new FakeGameServer();
        server.OnRequest = async request =>
        {
            if (request.Message.RequestCase == late)
            {
                await Task.Delay(TimeSpan.FromSeconds(125));
            }

            await server.AnswerAsync(request);
        };
        return server;
    }

    private static Task<Sc2Client> ConnectAsync(FakeGameServer server) =>
        server.ConnectAsync(new() { Timeout = TimeSpan.FromSeconds(2) });

    private static Task<Sc2Game> JoinAsync(Sc2Client client, FakeGameServer server) => Sc2Game.JoinLadderAsync(
        client,
        Sc2LadderArguments.Parse(["--GamePort", $"{server.Api.Port}", "--StartPort", "5690"]),
        Player,
        Timeout.InfiniteTimeSpan);
}
