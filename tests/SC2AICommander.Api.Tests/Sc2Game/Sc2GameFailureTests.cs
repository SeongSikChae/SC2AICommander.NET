using Google.Protobuf;
using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2GameFailureTests
{
    private const string Map = "Somewhere.SC2Map";

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("create_game", "error", DisplayName = "(1) create_game, error")]
    [DataRow("create_game", "disconnect", DisplayName = "(2) create_game, disconnect")]
    [DataRow("join_game", "error", DisplayName = "(3) join_game, error")]
    [DataRow("join_game", "disconnect", DisplayName = "(4) join_game, disconnect")]
    [DataRow("step", "error", DisplayName = "(5) step, error")]
    [DataRow("step", "disconnect", DisplayName = "(6) step, disconnect")]
    [DataRow("observation", "error", DisplayName = "(7) observation in step mode, error")]
    [DataRow("observation", "disconnect", DisplayName = "(8) observation in step mode, disconnect")]
    [DataRow("realtime observation", "error", DisplayName = "(9) observation in realtime, error")]
    [DataRow("realtime observation", "disconnect", DisplayName = "(10) observation in realtime, disconnect")]
    [DataRow("save_replay", "error", DisplayName = "(11) save_replay, error")]
    [DataRow("save_replay", "disconnect", DisplayName = "(12) save_replay, disconnect")]
    [DataRow("leave_game", "error", DisplayName = "(13) leave_game, error")]
    [DataRow("leave_game", "disconnect", DisplayName = "(14) leave_game, disconnect")]
    [DataRow("create_game", "type error", DisplayName = "(15) create_game, error of its type")]
    [DataRow("join_game", "type error", DisplayName = "(16) join_game, error of its type")]
    public async Task FailuresArriveAsFromTheClient(string call, string answer)
    {
        var kind = call switch
        {
            "create_game" => RequestCase.CreateGame,
            "join_game" => RequestCase.JoinGame,
            "step" => RequestCase.Step,
            "observation" or "realtime observation" => RequestCase.Observation,
            "save_replay" => RequestCase.SaveReplay,
            _ => RequestCase.LeaveGame,
        };

        // The status of the answer that tells of the failure. The server of the direct call answers the ping with it
        // too, so it has to be a status in which the client still sends the request.
        var status = (kind, answer) switch
        {
            (RequestCase.CreateGame, _) or (RequestCase.JoinGame, "type error") => Status.Launched,
            (RequestCase.JoinGame, _) => Status.InitGame,
            _ => Status.InGame,
        };

        Task FailAsync(FakeRequest request)
        {
            if (answer == "disconnect")
            {
                request.Connection.Close();
                return Task.CompletedTask;
            }

            if (answer == "error")
            {
                return request.Connection.SendAsync(
                    new Response { Id = request.Id, Status = status, Error = { "e1", "e2" } });
            }

            var response = request.NewResponse(status);
            if (kind == RequestCase.CreateGame)
            {
                response.CreateGame.Error = ResponseCreateGame.Types.Error.InvalidMapPath;
                response.CreateGame.ErrorDetails = "no such map";
            }
            else
            {
                response.JoinGame.Error = ResponseJoinGame.Types.Error.LaunchError;
                response.JoinGame.ErrorDetails = "not a map";
            }

            return request.Connection.SendAsync(response);
        }

        using var server = new FakeGameServer();
        server.OnRequest = request =>
            request.Message.RequestCase == kind ? FailAsync(request) : server.AnswerAsync(request);
        using var client = await server.ConnectAsync();
        async Task ReachTheRequestAsync()
        {
            var game = await Sc2Game.CreateAgainstComputerAsync(
                client,
                new() { MapPath = Map, Realtime = call == "realtime observation" },
                new() { Race = Race.Terran },
                new() { Race = Race.Terran, Difficulty = Difficulty.VeryEasy });
            var reached = kind switch
            {
                RequestCase.SaveReplay => game.SaveReplayAsync(
                    Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.SC2Replay")),
                RequestCase.LeaveGame => game.LeaveAsync(),
                _ => game.AdvanceAsync(),
            };
            await reached;
        }

        var throughGame = await Assert.ThrowsExactlyAsync<Sc2ClientException>(ReachTheRequestAsync);
        var failed = server.Requests.Single(request => request.Message.RequestCase == kind);

        using var direct = new FakeApiServer(status);
        direct.OnRequest = FailAsync;
        using var directClient = await direct.ConnectAsync();
        var throughClient = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => directClient.SendAsync(failed.Message.Clone()));
        await Task.Delay(500);

        Console.WriteLine($"{throughGame.Failure} [{string.Join("; ", throughGame.Errors)}]");
        Assert.AreEqual(throughClient.Failure, throughGame.Failure);
        CollectionAssert.AreEqual(throughClient.Errors.ToArray(), throughGame.Errors.ToArray());
        Assert.AreEqual(1, server.Requests.Count(request => request.Message.RequestCase == kind));
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(true, DisplayName = "(1) SC2 rejects the first save")]
    [DataRow(false, DisplayName = "(2) canceled while the file is written")]
    public async Task FailedSaveCanBeRetriedOnTheSameGame(bool rejectsFirst)
    {
        const int LargeReplay = 64 * 1024 * 1024;
        var replay = ByteString.CopyFrom(new byte[rejectsFirst ? 8 : LargeReplay]);
        var saves = 0;
        using var server = new FakeGameServer();
        server.OnRequest = request =>
        {
            if (request.Message.RequestCase != RequestCase.SaveReplay)
            {
                return server.AnswerAsync(request);
            }

            if (rejectsFirst && saves++ == 0)
            {
                return request.Connection.SendAsync(
                    new Response { Id = request.Id, Status = Status.InGame, Error = { "not now" } });
            }

            var response = server.ResponseTo(request);
            response.SaveReplay.Data = replay;
            return request.Connection.SendAsync(response);
        };
        using var client = await server.ConnectAsync();
        var game = await Sc2Game.CreateAgainstComputerAsync(
            client,
            new() { MapPath = Map },
            new() { Race = Race.Terran },
            new() { Race = Race.Terran, Difficulty = Difficulty.VeryEasy });
        var folder = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(folder, "game.SC2Replay");
        try
        {
            if (rejectsFirst)
            {
                var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => game.SaveReplayAsync(path));
                Assert.AreEqual(Sc2ClientFailure.RequestFailed, exception.Failure);
                Assert.IsEmpty(Directory.GetFileSystemEntries(folder));

                await game.SaveReplayAsync(path);

                Assert.AreEqual(replay.Length, new FileInfo(path).Length);
                return;
            }

            for (var round = 1; round <= 5; round++)
            {
                File.Delete(path);
                // Not disposed: the watcher may still report a file while it is being closed.
                var canceled = new CancellationTokenSource();
                using var watcher = new FileSystemWatcher(folder);
                watcher.Created += (_, _) => canceled.Cancel();
                watcher.EnableRaisingEvents = true;

                Exception? failure = null;
                try
                {
                    await game.SaveReplayAsync(path, canceled.Token);
                }
                catch (Exception e)
                {
                    failure = e;
                }

                Console.WriteLine($"Round {round}: {failure?.GetType().Name ?? "saved"}");
                if (failure is null)
                {
                    Assert.AreEqual(LargeReplay, new FileInfo(path).Length);
                }
                else
                {
                    Assert.IsInstanceOfType<OperationCanceledException>(failure);
                    Assert.IsEmpty(Directory.GetFileSystemEntries(folder));
                }
            }
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(true, DisplayName = "(1) the first side fails")]
    [DataRow(false, DisplayName = "(2) the second side fails")]
    public async Task JoinErrorOfOneSideDoesNotWaitForTheOther(bool firstFails)
    {
        using var firstServer = new FakeGameServer();
        using var secondServer = new FakeGameServer();
        foreach (var server in new[] { firstServer, secondServer })
        {
            var fails = (server == firstServer) == firstFails;
            server.OnRequest = request =>
            {
                if (request.Message.RequestCase != RequestCase.JoinGame)
                {
                    return server.AnswerAsync(request);
                }

                if (!fails)
                {
                    return Task.CompletedTask;
                }

                var response = server.ResponseTo(request);
                response.JoinGame.Error = ResponseJoinGame.Types.Error.NetworkError;
                return request.Connection.SendAsync(response);
            };
        }

        using var first = await firstServer.ConnectAsync();
        using var second = await secondServer.ConnectAsync();
        var player = new Sc2PlayerOptions { Race = Race.Terran };

        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => Sc2Game.CreateBotMatchAsync(first, second, new() { MapPath = Map }, player, player)
                .WaitAsync(TimeSpan.FromSeconds(5)));

        Assert.AreEqual(Sc2ClientFailure.RequestFailed, exception.Failure);
        Assert.AreEqual(nameof(ResponseJoinGame.Types.Error.NetworkError), exception.Errors[0]);
    }
}
