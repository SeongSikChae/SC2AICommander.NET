namespace SC2AICommander.Api.Tests;

[TestClass]
[DoNotParallelize]
public class Sc2LiveLadderTests
{
    [TestMethod]
    [Timeout(300_000)]
    [DataRow(false, DisplayName = "(1) step mode")]
    [DataRow(true, DisplayName = "(2) realtime")]
    public async Task LadderJoinedSidesPlayToTheResults(bool realtime)
    {
        using var live = LiveSc2.Begin();
        var firstSc2 = await live.StartAsync();
        var secondSc2 = await live.StartAsync();
        await LiveGame.CreateLadderGameAsync(firstSc2.Port, realtime);
        using var one = await LivePlayer.ConnectAsync(firstSc2);
        using var two = await LivePlayer.ConnectAsync(secondSc2);
        var (first, second) = await LiveGame.JoinLadderGameAsync(one, two, realtime);
        uint firstLoop = 0;
        uint secondLoop = 0;

        if (realtime)
        {
            async Task<uint> AdvanceThriceAsync(Sc2Game game, LivePlayer player)
            {
                uint loop = 0;
                for (var i = 0; i < 3; i++)
                {
                    loop = await LiveGame.AdvanceInRealtimeAsync(game, player, loop, 4);
                }

                return loop;
            }

            var loops = await Task.WhenAll(AdvanceThriceAsync(first, one), AdvanceThriceAsync(second, two));
            (firstLoop, secondLoop) = (loops[0], loops[1]);
        }
        else
        {
            await LiveGame.AdvanceBothAsync(first, second, 3);
        }

        await LiveGame.KillOwnUnitsAsync(one.Client);
        if (realtime)
        {
            async Task ToResultsAsync(Sc2Game game, LivePlayer player, uint loop)
            {
                while (game.Results is null)
                {
                    loop = await LiveGame.AdvanceInRealtimeAsync(game, player, loop, 4);
                }
            }

            await Task.WhenAll(ToResultsAsync(first, one, firstLoop), ToResultsAsync(second, two, secondLoop));
        }
        else
        {
            await LiveGame.PlayBothToResultsAsync(first, second);
        }

        Assert.HasCount(2, first.Results!);
        CollectionAssert.AreEqual(
            LiveGame.Pairs(first.Results!).ToArray(), LiveGame.Pairs(second.Results!).ToArray());
    }
}
