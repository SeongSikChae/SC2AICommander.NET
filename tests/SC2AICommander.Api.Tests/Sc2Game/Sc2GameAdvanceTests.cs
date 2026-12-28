using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2GameAdvanceTests
{
    [TestMethod]
    [Timeout(60_000)]
    public async Task RealtimeReturnsTheFirstObservationFarEnough()
    {
        var loops = new Queue<uint>([3, 9, 10, 14, 19, 20, 100, 105, 110]);
        using var server = new FakeGameServer();
        server.OnRequest = request => request.Message.RequestCase == Request.RequestOneofCase.Observation
            ? request.Connection.SendAsync(FakeGameServer.ObservationAt(request, loops.Dequeue()))
            : server.AnswerAsync(request);
        using var client = await server.ConnectAsync();
        var game = await CreateAsync(client, realtime: true, stepSize: 10);
        uint[] returned = [10, 20, 100, 110];
        int[] observations = [3, 6, 7, 9];

        for (var advance = 0; advance < returned.Length; advance++)
        {
            var observation = await game.AdvanceAsync();
            await Task.Delay(500);

            Assert.AreEqual(returned[advance], observation.Observation.GameLoop);
            Assert.AreEqual(observations[advance], Count(server, Request.RequestOneofCase.Observation));
            Assert.AreEqual(0, Count(server, Request.RequestOneofCase.Step));
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task RealtimeAdvanceMergesEventsInOrder()
    {
        // The game loop and the markers of each observation. A marker stands for one item of each of the five lists.
        (uint Loop, uint[] Markers)[] observed =
        [
            (2, [1]), (5, [2]), (6, []), (11, [3]),
            (15, [4]), (21, [5]),
            (22, [6]), (23, []),
        ];
        var next = 0;
        using var server = new FakeGameServer();
        server.OnRequest = request =>
        {
            if (request.Message.RequestCase != Request.RequestOneofCase.Observation)
            {
                return server.AnswerAsync(request);
            }

            var (loop, markers) = observed[next++];
            var response = loop == 23
                ? FakeGameServer.ResultObservationAt(request, loop)
                : FakeGameServer.ObservationAt(request, loop);
            var observation = response.Observation;
            foreach (var marker in markers)
            {
                observation.Actions.Add(new SC2APIProtocol.Action { GameLoop = marker });
                observation.ActionErrors.Add(new ActionError { UnitTag = marker });
                observation.Chat.Add(new ChatReceived { Message = $"{marker}" });
                observation.Observation.Alerts.Add((Alert)marker);
                // Loop 11 is an observation without raw_data.event.
                if (loop != 11)
                {
                    observation.Observation.RawData ??= new ObservationRaw { Event = new Event() };
                    observation.Observation.RawData.Event.DeadUnits.Add(marker);
                }
            }

            if (loop == 11)
            {
                observation.Observation.RawData = new ObservationRaw();
            }

            if (loop == 23)
            {
                observation.Chat.Add(new ChatReceived { Message = "7" });
            }

            return request.Connection.SendAsync(response);
        };
        using var client = await server.ConnectAsync();
        var game = await CreateAsync(client, realtime: true, stepSize: 10);

        var first = await game.AdvanceAsync();
        AssertEvents(first, [1, 2, 3], chat: [1, 2, 3], dead: [1, 2]);

        var second = await game.AdvanceAsync();
        AssertEvents(second, [4, 5], chat: [4, 5], dead: [4, 5]);

        var third = await game.AdvanceAsync();
        AssertEvents(third, [6], chat: [6, 7], dead: [6]);
        Assert.HasCount(2, third.PlayerResult);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(true, DisplayName = "(1) the step is rejected")]
    [DataRow(false, DisplayName = "(2) the client already knows the game ended")]
    public async Task EndedStepOrStatusStillReturnsTheResults(bool stepIsRejected)
    {
        using var server = new FakeGameServer();
        server.OnRequest = request => request.Message.RequestCase switch
        {
            Request.RequestOneofCase.Step => request.Connection.SendAsync(new Response
            {
                Id = request.Id,
                Status = Status.Ended,
                Error = { "Game has already ended" },
            }),
            Request.RequestOneofCase.Ping => request.Connection.SendAsync(request.NewResponse(Status.Ended)),
            Request.RequestOneofCase.Observation =>
                request.Connection.SendAsync(FakeGameServer.ResultObservationAt(request, 40)),
            _ => server.AnswerAsync(request),
        };
        using var client = await server.ConnectAsync();
        var game = await CreateAsync(client, realtime: false, stepSize: 4);
        if (!stepIsRejected)
        {
            await client.SendAsync(new Request { Ping = new RequestPing() });
            Assert.AreEqual(Status.Ended, client.Status);
        }

        var observation = await game.AdvanceAsync();

        Assert.HasCount(2, observation.PlayerResult);
        Assert.HasCount(2, game.Results!);
        Assert.AreEqual(Result.Victory, game.Result);
        Assert.AreEqual(stepIsRejected ? 1 : 0, Count(server, Request.RequestOneofCase.Step));
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false, true, DisplayName = "(1) step mode, the connection closes")]
    [DataRow(true, true, DisplayName = "(2) realtime, the connection closes")]
    [DataRow(false, false, DisplayName = "(3) the game is left")]
    public async Task ResultsSurviveFailuresAfterTheEnd(bool realtime, bool disconnects)
    {
        using var server = new FakeGameServer();
        server.OnRequest = async request =>
        {
            if (request.Message.RequestCase != Request.RequestOneofCase.Observation)
            {
                await server.AnswerAsync(request);
                return;
            }

            await request.Connection.SendAsync(FakeGameServer.ResultObservationAt(request, 40));
            if (disconnects)
            {
                request.Connection.Close();
            }
        };
        using var client = await server.ConnectAsync();
        var game = await CreateAsync(client, realtime, stepSize: 4);

        var observation = await game.AdvanceAsync();

        Assert.HasCount(2, observation.PlayerResult);
        var results = game.Results!;
        CollectionAssert.AreEqual(observation.PlayerResult.ToArray(), results.ToArray());
        if (disconnects)
        {
            var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.SC2Replay");
            var save = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => game.SaveReplayAsync(path));
            var leave = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => game.LeaveAsync());
            Assert.AreEqual(Sc2ClientFailure.ConnectionLost, save.Failure);
            Assert.AreEqual(Sc2ClientFailure.ConnectionLost, leave.Failure);
            Assert.IsFalse(File.Exists(path));
        }
        else
        {
            await game.LeaveAsync();
        }

        CollectionAssert.AreEqual(results.ToArray(), game.Results!.ToArray());
        Assert.AreEqual(Result.Victory, game.Result);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(false, DisplayName = "(1) with results")]
    [DataRow(true, DisplayName = "(2) with results, then left")]
    public async Task AdvanceAfterTheResultsSendsNothing(bool leaves)
    {
        using var server = new FakeGameServer();
        server.OnRequest = request => request.Message.RequestCase == Request.RequestOneofCase.Observation
            ? request.Connection.SendAsync(FakeGameServer.ResultObservationAt(request, 40))
            : server.AnswerAsync(request);
        using var client = await server.ConnectAsync();
        var game = await CreateAsync(client, realtime: false, stepSize: 4);
        await game.AdvanceAsync();
        var results = game.Results!.ToArray();
        if (leaves)
        {
            await game.LeaveAsync();
        }

        var received = server.Requests.Count;

        var exception = await Assert.ThrowsExactlyAsync<Sc2GameException>(() => game.AdvanceAsync());
        await Task.Delay(500);

        Assert.AreEqual(Sc2GameFailure.GameEnded, exception.Failure);
        Assert.HasCount(received, server.Requests);
        CollectionAssert.AreEqual(results, game.Results!.ToArray());
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("canceled while waiting", DisplayName = "(1) canceled while an answer is awaited")]
    [DataRow("canceled between", DisplayName = "(2) canceled between two observations")]
    [DataRow("opponent timeout", DisplayName = "(3) opponent timeout")]
    [DataRow("client timeout", DisplayName = "(4) client timeout")]
    [DataRow("request failed", DisplayName = "(5) request failed")]
    [DataRow("canceled twice", DisplayName = "(6) canceled twice")]
    [DataRow("game ends", DisplayName = "(7) canceled, then the game ends")]
    public async Task UnfinishedRealtimeAdvanceKeepsItsEventsForTheNext(string ending)
    {
        // Observation n of the server has the marker n in each of the five lists.
        uint[] loops = ending switch
        {
            "canceled between" => [1, 2, 3, 4, 10, 20],
            "canceled twice" => [1, 2, 3, 4, 5, 6, 7, 10, 20],
            "game ends" => [1, 2, 3, 4, 5, 6],
            _ => [1, 2, 3, 4, 5, 10, 20],
        };
        // The observations whose answer is held back until the advance that asked has ended.
        int[] held = ending switch
        {
            "canceled while waiting" or "opponent timeout" or "client timeout" or "game ends" => [4],
            "canceled twice" => [4, 7],
            _ => [],
        };
        var observed = 0;
        using var cancellation = new CancellationTokenSource();
        var current = cancellation;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var server = new FakeGameServer();
        server.OnRequest = async request =>
        {
            if (request.Message.RequestCase != Request.RequestOneofCase.Observation)
            {
                await server.AnswerAsync(request);
                return;
            }

            var number = ++observed;
            if (ending == "request failed" && number == 4)
            {
                await request.Connection.SendAsync(
                    new Response { Id = request.Id, Status = Status.InGame, Error = { "not now" } });
                return;
            }

            var response = ending == "game ends" && number == 6
                ? FakeGameServer.ResultObservationAt(request, loops[number - 1])
                : FakeGameServer.ObservationAt(request, loops[number - 1]);
            // The observation the next advance of row 2 returns brings nothing of its own.
            if (ending != "canceled between" || number != 5)
            {
                AddMarker(response.Observation, (uint)number);
            }

            if (held.Contains(number))
            {
                var released = release.Task;
                if (ending is not ("opponent timeout" or "client timeout"))
                {
                    await current.CancelAsync();
                }

                await released;
            }

            await request.Connection.SendAsync(response);
        };
        var answered = 0;
        var options = new Sc2ClientOptions
        {
            Timeout = TimeSpan.FromSeconds(ending == "client timeout" ? 2 : 30),
            // Called for an answer before the request returns it, so the advance is canceled between two requests.
            Log = line =>
            {
                if (ending == "canceled between" && line.StartsWith("request=Observation ") && ++answered == 3)
                {
                    cancellation.Cancel();
                }
            },
        };
        using var client = await server.ConnectAsync(options);
        var game = ending == "opponent timeout"
            ? await Sc2Game.JoinLadderAsync(
                client,
                Sc2LadderArguments.Parse(["--GamePort", "5677", "--StartPort", "5690", "--RealTime"]),
                new() { Race = Race.Terran, StepSize = 10 },
                TimeSpan.FromSeconds(2))
            : await CreateAsync(client, realtime: true, stepSize: 10);

        async Task AssertEndsWithoutAnObservationAsync()
        {
            if (ending is "opponent timeout" or "client timeout" or "request failed")
            {
                var failure = await Assert.ThrowsExactlyAsync<Sc2ClientException>(() => game.AdvanceAsync());
                Assert.AreEqual(
                    ending == "request failed" ? Sc2ClientFailure.RequestFailed : Sc2ClientFailure.Timeout,
                    failure.Failure);
            }
            else
            {
                await Assert.ThrowsAsync<OperationCanceledException>(() => game.AdvanceAsync(current.Token));
            }

            release.SetResult();
            release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        await AssertEndsWithoutAnObservationAsync();
        if (ending == "canceled twice")
        {
            using var again = new CancellationTokenSource();
            current = again;
            await AssertEndsWithoutAnObservationAsync();
        }

        uint[] kept = ending switch
        {
            "canceled between" => [1, 2, 3, 4],
            "canceled twice" => [1, 2, 3, 5, 6, 8],
            _ => [1, 2, 3, 5, 6],
        };
        var next = await game.AdvanceAsync();
        AssertEvents(next, kept, chat: kept, dead: kept);

        if (ending == "game ends")
        {
            Assert.HasCount(2, next.PlayerResult);
            return;
        }

        uint[] own = [ending == "canceled between" ? 6u : kept[^1] + 1];
        var after = await game.AdvanceAsync();
        AssertEvents(after, own, chat: own, dead: own);
    }

    private static void AddMarker(ResponseObservation observation, uint marker)
    {
        observation.Actions.Add(new SC2APIProtocol.Action { GameLoop = marker });
        observation.ActionErrors.Add(new ActionError { UnitTag = marker });
        observation.Chat.Add(new ChatReceived { Message = $"{marker}" });
        observation.Observation.Alerts.Add((Alert)marker);
        observation.Observation.RawData ??= new ObservationRaw { Event = new Event() };
        observation.Observation.RawData.Event.DeadUnits.Add(marker);
    }

    private static Task<Sc2Game> CreateAsync(Sc2Client client, bool realtime, int stepSize) =>
        Sc2Game.CreateAgainstComputerAsync(
            client,
            new() { MapPath = "Somewhere.SC2Map", Realtime = realtime },
            new() { Race = Race.Terran, StepSize = stepSize },
            new() { Race = Race.Terran, Difficulty = Difficulty.VeryEasy });

    private static int Count(FakeGameServer server, Request.RequestOneofCase kind) =>
        server.Requests.Count(request => request.Message.RequestCase == kind);

    private static void AssertEvents(ResponseObservation observation, uint[] markers, uint[] chat, uint[] dead)
    {
        CollectionAssert.AreEqual(markers, observation.Actions.Select(action => action.GameLoop).ToArray());
        CollectionAssert.AreEqual(
            markers, observation.ActionErrors.Select(error => (uint)error.UnitTag).ToArray());
        CollectionAssert.AreEqual(
            chat, observation.Chat.Select(message => uint.Parse(message.Message)).ToArray());
        CollectionAssert.AreEqual(
            dead, observation.Observation.RawData.Event.DeadUnits.Select(tag => (uint)tag).ToArray());
        CollectionAssert.AreEqual(
            markers, observation.Observation.Alerts.Select(alert => (uint)alert).ToArray());
    }
}
