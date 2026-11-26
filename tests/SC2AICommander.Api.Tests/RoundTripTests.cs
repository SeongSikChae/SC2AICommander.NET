using Google.Protobuf;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class RoundTripTests
{
    private static Request RoundTrip(Request m) => Request.Parser.ParseFrom(m.ToByteArray());

    private static Response RoundTrip(Response m) => Response.Parser.ParseFrom(m.ToByteArray());

    [TestMethod]
    public void RequestRoundTripKeepsValues()
    {
        var create = new RequestCreateGame { LocalMap = new LocalMap { MapPath = "Maps/Test.SC2Map" } };
        create.PlayerSetup.Add(new PlayerSetup { Type = PlayerType.Participant, Race = Race.Terran });
        create.PlayerSetup.Add(new PlayerSetup { Type = PlayerType.Computer, Race = Race.Zerg, Difficulty = Difficulty.Easy });

        var cases = new (Request Request, Request.RequestOneofCase Case)[]
        {
            (new Request { Id = 1, Ping = new RequestPing() }, Request.RequestOneofCase.Ping),
            (new Request { Id = 2, Data = new RequestData { UnitTypeId = true } }, Request.RequestOneofCase.Data),
            (new Request { Id = 3, GameInfo = new RequestGameInfo() }, Request.RequestOneofCase.GameInfo),
            (new Request { Id = 4, CreateGame = create }, Request.RequestOneofCase.CreateGame),
            (new Request { Id = 5, JoinGame = new RequestJoinGame { Race = Race.Protoss, Options = new InterfaceOptions { Raw = true } } }, Request.RequestOneofCase.JoinGame),
        };

        foreach (var (request, expectedCase) in cases)
        {
            var back = RoundTrip(request);
            Assert.AreEqual(request, back);
            Assert.AreEqual(expectedCase, request.RequestCase);
            Assert.AreEqual(expectedCase, back.RequestCase);
            Assert.AreEqual(request.Id, back.Id);
        }

        var createBack = RoundTrip(cases[3].Request).CreateGame;
        Assert.AreEqual("Maps/Test.SC2Map", createBack.LocalMap.MapPath);
        Assert.AreEqual(2, createBack.PlayerSetup.Count);
    }

    [TestMethod]
    public void ResponseRoundTripKeepsValues()
    {
        var gameInfo = new ResponseGameInfo { MapName = "Test" };
        gameInfo.PlayerInfo.Add(new PlayerInfo { PlayerId = 1, Type = PlayerType.Participant, RaceRequested = Race.Terran });

        var cases = new (Response Response, Response.ResponseOneofCase Case)[]
        {
            (new Response { Id = 10, Status = Status.InGame, Ping = new ResponsePing { GameVersion = "5.0.16.97563", BaseBuild = 97563 } }, Response.ResponseOneofCase.Ping),
            (new Response { Id = 11, Status = Status.Launched, CreateGame = new ResponseCreateGame { Error = ResponseCreateGame.Types.Error.MissingMap, ErrorDetails = "no map" } }, Response.ResponseOneofCase.CreateGame),
            (new Response { Id = 12, Status = Status.InGame, GameInfo = gameInfo }, Response.ResponseOneofCase.GameInfo),
            (new Response { Id = 13, Status = Status.Ended, Quit = new ResponseQuit() }, Response.ResponseOneofCase.Quit),
        };

        foreach (var (response, expectedCase) in cases)
        {
            response.Error.Add($"first error {response.Id}");
            response.Error.Add($"second error {response.Id}");

            var back = RoundTrip(response);
            Assert.AreEqual(response, back);
            Assert.AreEqual(expectedCase, response.ResponseCase);
            Assert.AreEqual(expectedCase, back.ResponseCase);
            Assert.AreEqual(response.Id, back.Id);
            Assert.AreEqual(response.Status, back.Status);
            CollectionAssert.AreEqual(new[] { $"first error {response.Id}", $"second error {response.Id}" }, back.Error.ToArray());
        }
    }

    [TestMethod]
    public void OptionalPresenceIsPreserved()
    {
        // 스칼라
        Assert.IsFalse(RoundTrip(new Request { Ping = new RequestPing() }).HasId);
        Assert.IsTrue(RoundTrip(new Request { Id = 0, Ping = new RequestPing() }).HasId);

        // 열거형
        Assert.IsFalse(RoundTrip(new Response { Id = 1 }).HasStatus);
        Assert.IsTrue(RoundTrip(new Response { Status = Status.Launched }).HasStatus);

        // 문자열, 안에 든 메시지의 스칼라
        var ping = RoundTrip(new Response { Ping = new ResponsePing { GameVersion = "", BaseBuild = 0 } }).Ping;
        Assert.IsTrue(ping.HasGameVersion);
        Assert.IsTrue(ping.HasBaseBuild);
        Assert.IsFalse(ping.HasDataVersion);

        // bytes
        var withEmptyBytes = RoundTrip(new Response
        {
            GameInfo = new ResponseGameInfo { StartRaw = new StartRaw { PathingGrid = new ImageData { Data = ByteString.Empty } } }
        }).GameInfo.StartRaw;
        Assert.IsTrue(withEmptyBytes.PathingGrid.HasData);
        Assert.IsNull(withEmptyBytes.TerrainHeight);

        var withoutBytes = RoundTrip(new Response
        {
            GameInfo = new ResponseGameInfo { StartRaw = new StartRaw { PathingGrid = new ImageData() } }
        }).GameInfo.StartRaw;
        Assert.IsNotNull(withoutBytes.PathingGrid);
        Assert.IsFalse(withoutBytes.PathingGrid.HasData);

        // 메시지형
        Assert.IsNotNull(RoundTrip(new Request { JoinGame = new RequestJoinGame { Options = new InterfaceOptions() } }).JoinGame.Options);
        Assert.IsNull(RoundTrip(new Request { JoinGame = new RequestJoinGame() }).JoinGame.Options);
    }
}
