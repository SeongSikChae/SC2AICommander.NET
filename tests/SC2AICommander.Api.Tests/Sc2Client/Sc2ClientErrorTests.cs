using Google.Protobuf.Reflection;
using SC2APIProtocol;

namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2ClientErrorTests
{
    [TestMethod]
    [Timeout(60_000)]
    public async Task RejectedRequestReportsSc2Error()
    {
        Response? sent = null;
        using var server = new FakeApiServer();
        server.OnRequest = request =>
        {
            if (request.Message.RequestCase != Request.RequestOneofCase.JoinGame)
            {
                return request.AnswerAsync();
            }

            sent = new Response { Id = request.Id, Status = Status.InitGame, Error = { "first", "second" } };
            return request.Connection.SendAsync(sent);
        };
        using var client = await server.ConnectAsync();

        var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
            () => client.SendAsync(new Request { JoinGame = new RequestJoinGame() }));

        Assert.AreEqual(Sc2ClientFailure.RequestFailed, exception.Failure);
        CollectionAssert.AreEqual(new[] { "first", "second" }, exception.Errors.ToArray());
        Assert.AreEqual(sent, exception.Response);
        Assert.AreEqual(Status.InitGame, exception.Status);
        Assert.AreEqual(Status.InitGame, client.Status);
        var ping = await client.SendAsync(new Request { Ping = new RequestPing() });
        Assert.AreEqual(server.Requests[^1].Id, ping.Id);
        Assert.AreEqual(Response.ResponseOneofCase.Ping, ping.ResponseCase);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("create_game", Status.InGame)]
    [DataRow("join_game", Status.Launched)]
    [DataRow("restart_game", Status.Ended)]
    [DataRow("start_replay", Status.Launched)]
    [DataRow("replay_info", Status.Launched)]
    [DataRow("save_map", Status.Launched)]
    [DataRow("map_command", Status.InGame)]
    public async Task TypeErrorFailsTheRequest(string kind, Status status)
    {
        var field = Response.Descriptor.FindFieldByName(kind);
        var errorField = field.MessageType.FindFieldByName("error");
        var detailsField = field.MessageType.FindFieldByName("error_details");
        var values = errorField.EnumType.Values;
        const int Unnamed = 9999;
        var numbers = new List<int> { values[0].Number, Unnamed };
        if (values.Count > 1)
        {
            numbers.Add(values[^1].Number);
        }

        var number = 0;
        var withTopErrors = false;
        Response? sent = null;
        using var server = new FakeApiServer(status);
        server.OnRequest = request =>
        {
            sent = request.NewResponse();
            var result = (Google.Protobuf.IMessage)field.Accessor.GetValue(sent);
            errorField.Accessor.SetValue(result, Enum.ToObject(errorField.EnumType.ClrType, number));
            if (detailsField is not null && number != Unnamed)
            {
                detailsField.Accessor.SetValue(result, "detail-text");
            }

            if (withTopErrors)
            {
                sent.Error.Add("top1");
                sent.Error.Add("top2");
            }

            return request.Connection.SendAsync(sent);
        };
        using var client = await server.ConnectAsync();

        foreach (var value in numbers)
        {
            number = value;
            withTopErrors = value == numbers[0];

            var exception = await Assert.ThrowsExactlyAsync<Sc2ClientException>(
                () => client.SendAsync(RequestOf(kind)));

            Console.WriteLine(string.Join(" | ", exception.Errors));
            Assert.AreEqual(Sc2ClientFailure.RequestFailed, exception.Failure);
            var name = errorField.EnumType.FindValueByNumber(value)?.Name ?? $"{value}";
            Assert.Contains(name, exception.Errors[0]);
            if (detailsField is not null && value != Unnamed)
            {
                Assert.Contains("detail-text", exception.Errors[0]);
            }

            CollectionAssert.AreEqual(
                withTopErrors ? new[] { "top1", "top2" } : [], exception.Errors.Skip(1).ToArray());
            Assert.AreEqual(sent, exception.Response);
            Assert.AreEqual(status, exception.Status);
        }
    }

    [TestMethod]
    [Timeout(60_000)]
    public async Task WarningIsReturnedWithTheResponse()
    {
        using var server = new FakeApiServer();
        server.OnRequest = request =>
        {
            var response = request.NewResponse();
            response.Error.Add("warn");
            return request.Connection.SendAsync(response);
        };
        using var client = await server.ConnectAsync();

        var ping = await client.SendAsync(new Request { Ping = new RequestPing() });
        var created = await client.SendAsync(new Request { CreateGame = new RequestCreateGame() });

        Assert.AreEqual(Response.ResponseOneofCase.Ping, ping.ResponseCase);
        Assert.AreEqual(Response.ResponseOneofCase.CreateGame, created.ResponseCase);
        CollectionAssert.AreEqual(new[] { "warn" }, ping.Error.ToArray());
        CollectionAssert.AreEqual(new[] { "warn" }, created.Error.ToArray());
    }

    private static Request RequestOf(string kind)
    {
        var request = new Request();
        FieldDescriptor field = Request.Descriptor.FindFieldByName(kind);
        field.Accessor.SetValue(request, FakeApiServer.NewMessage(field));
        return request;
    }
}
