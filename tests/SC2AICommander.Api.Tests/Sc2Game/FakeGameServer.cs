using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

/// <summary>A <see cref="FakeApiServer"/> that answers as an SC2 with a game would.</summary>
internal sealed class FakeGameServer : IDisposable
{
    // Changed only while a request is handled, which happens one request at a time.
    private uint _gameLoop;

    public FakeGameServer()
    {
        OnRequest = AnswerAsync;
        Api.OnRequest = request => OnRequest(request);
    }

    public FakeApiServer Api { get; } = new();

    /// <summary>Handles every request after the ping. Without a change it answers as SC2 would.</summary>
    public Func<FakeRequest, Task> OnRequest { get; set; }

    public IReadOnlyList<FakeRequest> Requests => Api.Requests;

    public Task<Sc2Client> ConnectAsync(Sc2ClientOptions? options = null) => Api.ConnectAsync(options);

    public void Dispose() => Api.Dispose();

    public Task AnswerAsync(FakeRequest request) => request.Connection.SendAsync(ResponseTo(request));

    /// <summary>The answer SC2 would give. A step moves the game loop.</summary>
    public Response ResponseTo(FakeRequest request)
    {
        switch (request.Message.RequestCase)
        {
            case Request.RequestOneofCase.CreateGame:
                return request.NewResponse(Status.InitGame);
            case Request.RequestOneofCase.JoinGame:
                var joined = request.NewResponse(Status.InGame);
                joined.JoinGame.PlayerId = 1;
                return joined;
            case Request.RequestOneofCase.Step:
                _gameLoop += request.Message.Step.Count;
                return request.NewResponse(Status.InGame);
            case Request.RequestOneofCase.Observation:
                return ObservationAt(request, _gameLoop);
            case Request.RequestOneofCase.SaveReplay:
                var saved = request.NewResponse(Status.InGame);
                saved.SaveReplay.Data = ByteString.CopyFrom(1, 2, 3, 4, 5, 6, 7, 8);
                return saved;
            case Request.RequestOneofCase.LeaveGame:
                return request.NewResponse(Status.Launched);
            default:
                return request.NewResponse();
        }
    }

    public static Response ObservationAt(FakeRequest request, uint gameLoop)
    {
        var response = request.NewResponse(Status.InGame);
        response.Observation.Observation = new Observation { GameLoop = gameLoop };
        return response;
    }

    /// <summary>The observation of a game that has ended: player 1 won and player 2 lost.</summary>
    public static Response ResultObservationAt(FakeRequest request, uint gameLoop)
    {
        var response = ObservationAt(request, gameLoop);
        response.Status = Status.Ended;
        response.Observation.PlayerResult.Add(new PlayerResult { PlayerId = 1, Result = Result.Victory });
        response.Observation.PlayerResult.Add(new PlayerResult { PlayerId = 2, Result = Result.Defeat });
        return response;
    }
}
