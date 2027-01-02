using Google.Protobuf;
using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;

namespace SC2AICommander.Api.Tests;

/// <summary>Which way a test makes its game.</summary>
public enum LiveGameKind
{
    Computer,
    BotMatch,
    Ladder,
}

[TestClass]
[DoNotParallelize]
public class Sc2LiveDefaultsTests
{
    [TestMethod]
    [Timeout(240_000)]
    [DataRow(LiveGameKind.Computer, DisplayName = "(1) against the computer")]
    [DataRow(LiveGameKind.BotMatch, DisplayName = "(2) bot match")]
    [DataRow(LiveGameKind.Ladder, DisplayName = "(3) ladder")]
    public async Task JoinRequestsAskForRawScoreAndHiddenUnits(LiveGameKind kind)
    {
        using var live = LiveSc2.Begin();
        using var games = await Games.StartAsync(live, kind, realtime: false);

        var joins = games.Sides
            .SelectMany(side => side.Player.Sent.Of(RequestCase.JoinGame))
            .Select(sent => sent.Request.JoinGame)
            .ToList();

        Assert.HasCount(kind == LiveGameKind.Computer ? 1 : 2, joins);
        var options = new InterfaceOptions
        {
            Raw = true, Score = true, ShowCloaked = true, ShowBurrowedShadows = true,
        }.ToByteArray();
        foreach (var join in joins)
        {
            Console.WriteLine(join);
            CollectionAssert.AreEqual(options, join.Options.ToByteArray());
            foreach (var name in new[] { "player_name", "host_ip", "shared_port", "observed_player_id" })
            {
                var field = RequestJoinGame.Descriptor.FindFieldByName(name);
                Assert.IsFalse(field.Accessor.HasValue(join), name);
            }
        }
    }

    [TestMethod]
    [Timeout(240_000)]
    [DataRow(LiveGameKind.Computer, false, DisplayName = "(1) against the computer, step mode")]
    [DataRow(LiveGameKind.Computer, true, DisplayName = "(2) against the computer, realtime")]
    [DataRow(LiveGameKind.BotMatch, false, DisplayName = "(3) bot match, step mode")]
    [DataRow(LiveGameKind.BotMatch, true, DisplayName = "(4) bot match, realtime")]
    [DataRow(LiveGameKind.Ladder, false, DisplayName = "(5) ladder, step mode")]
    [DataRow(LiveGameKind.Ladder, true, DisplayName = "(6) ladder, realtime")]
    public async Task DefaultStepSizeIsFourLoops(LiveGameKind kind, bool realtime)
    {
        using var live = LiveSc2.Begin();
        using var games = await Games.StartAsync(live, kind, realtime);

        async Task AdvanceFiveTimesAsync(Sc2Game game, LivePlayer player)
        {
            uint previous = 0;
            var loops = new List<uint>();
            for (var i = 0; i < 5; i++)
            {
                if (realtime)
                {
                    previous = await LiveGame.AdvanceInRealtimeAsync(game, player, previous, 4);
                }
                else
                {
                    var mark = player.Sent.Count;
                    var loop = (await game.AdvanceAsync()).Observation.GameLoop;
                    Assert.AreEqual(4u, player.Sent.Of(RequestCase.Step, mark).Single().Request.Step.Count);
                    if (i == 0 && kind != LiveGameKind.Computer)
                    {
                        Assert.IsGreaterThanOrEqualTo(4u, loop);
                    }
                    else
                    {
                        Assert.AreEqual(previous + 4, loop);
                    }

                    previous = loop;
                }

                loops.Add(previous);
            }

            Console.WriteLine(string.Join(" ", loops));
        }

        await Task.WhenAll(games.Sides.Select(side => AdvanceFiveTimesAsync(side.Game, side.Player)));
    }

    /// <summary>A game made in one of the three ways, with every side this program plays.</summary>
    private sealed class Games(IReadOnlyList<(Sc2Game Game, LivePlayer Player)> sides) : IDisposable
    {
        public IReadOnlyList<(Sc2Game Game, LivePlayer Player)> Sides { get; } = sides;

        // The step size is left as it is.
        public static async Task<Games> StartAsync(LiveSc2 live, LiveGameKind kind, bool realtime)
        {
            var firstSc2 = await live.StartAsync();
            if (kind == LiveGameKind.Computer)
            {
                var only = await LivePlayer.ConnectAsync(firstSc2);
                return new Games([(await LiveGame.CreateAsync(only, realtime), only)]);
            }

            var secondSc2 = await live.StartAsync();
            if (kind == LiveGameKind.Ladder)
            {
                await LiveGame.CreateLadderGameAsync(firstSc2.Port, realtime);
            }

            var one = await LivePlayer.ConnectAsync(firstSc2);
            var two = await LivePlayer.ConnectAsync(secondSc2);
            var (first, second) = kind == LiveGameKind.Ladder
                ? await LiveGame.JoinLadderGameAsync(one, two, realtime)
                : await LiveGame.CreateBotMatchAsync(one, two, realtime);
            return new Games([(first, one), (second, two)]);
        }

        public void Dispose()
        {
            foreach (var (_, player) in Sides)
            {
                player.Dispose();
            }
        }
    }
}
