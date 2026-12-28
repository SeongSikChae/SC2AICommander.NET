namespace SC2AICommander.Api.Tests;

[TestClass]
public class Sc2LadderArgumentsTests
{
    [TestMethod]
    [Timeout(60_000)]
    [DataRow(
        "--GamePort 10001 --LadderServer 172.18.0.5 --StartPort 10001 --OpponentId abc",
        "172.18.0.5", 10001, 10001, "abc", false,
        DisplayName = "(1) AI Arena")]
    [DataRow(
        "--GamePort 5677 --StartPort 5690 --LadderServer 127.0.0.1 --OpponentId abc --RealTime",
        "127.0.0.1", 5677, 5690, "abc", true,
        DisplayName = "(2) Sc2LadderServer, realtime")]
    [DataRow(
        "--GamePort 5678 --StartPort 5690 --LadderServer 127.0.0.1 --OpponentId --RealTime",
        "127.0.0.1", 5678, 5690, null, true,
        DisplayName = "(3) Sc2LadderServer, empty opponent id")]
    [DataRow(
        "--RealTime --OpponentId a --StartPort 1 --LadderServer h --GamePort 65535",
        "h", 65535, 1, "a", true,
        DisplayName = "(4) another order")]
    [DataRow(
        "bot.dll --ComputerOpponent 1 --Unknown --GamePort 5 --StartPort 6 --ComputerRace terran",
        "127.0.0.1", 5, 6, null, false,
        DisplayName = "(5) unknown arguments")]
    public void ArgumentsOfBothLaddersAreRead(
        string line, string ladderServer, int gamePort, int startPort, string? opponentId, bool realtime)
    {
        var arguments = Sc2LadderArguments.Parse(line.Split(' '));

        Assert.AreEqual(ladderServer, arguments.LadderServer);
        Assert.AreEqual(gamePort, arguments.GamePort);
        Assert.AreEqual(startPort, arguments.StartPort);
        Assert.AreEqual(opponentId, arguments.OpponentId);
        Assert.AreEqual(realtime, arguments.Realtime);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow(new string[0], false, DisplayName = "(1) none of them")]
    [DataRow(new[] { "--LadderServer" }, false, DisplayName = "(2) LadderServer last")]
    [DataRow(new[] { "--LadderServer", "" }, false, DisplayName = "(3) empty LadderServer")]
    [DataRow(new[] { "--LadderServer", "--RealTime" }, true, DisplayName = "(4) LadderServer before RealTime")]
    [DataRow(new[] { "--OpponentId" }, false, DisplayName = "(5) OpponentId last")]
    [DataRow(new[] { "--OpponentId", "" }, false, DisplayName = "(6) empty OpponentId")]
    public void MissingOptionalArgumentsGetTheDefaults(string[] rest, bool realtime)
    {
        var arguments = Sc2LadderArguments.Parse(["--GamePort", "100", "--StartPort", "200", .. rest]);

        Assert.AreEqual("127.0.0.1", arguments.LadderServer);
        Assert.IsNull(arguments.OpponentId);
        Assert.AreEqual(realtime, arguments.Realtime);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("--GamePort", new string[0], DisplayName = "(1) no GamePort")]
    [DataRow("--GamePort", new[] { "--GamePort" }, DisplayName = "(2) GamePort last")]
    [DataRow("--GamePort", new[] { "--GamePort", "" }, DisplayName = "(3) empty GamePort")]
    [DataRow("--GamePort", new[] { "--GamePort", "--RealTime" }, DisplayName = "(4) GamePort before RealTime")]
    [DataRow("--GamePort", new[] { "--GamePort", "abc" }, DisplayName = "(5) GamePort abc")]
    [DataRow("--GamePort", new[] { "--GamePort", "1.5" }, DisplayName = "(6) GamePort 1.5")]
    [DataRow("--GamePort", new[] { "--GamePort", "0" }, DisplayName = "(7) GamePort 0")]
    [DataRow("--GamePort", new[] { "--GamePort", "-1" }, DisplayName = "(8) GamePort -1")]
    [DataRow("--GamePort", new[] { "--GamePort", "65536" }, DisplayName = "(9) GamePort 65536")]
    [DataRow("--StartPort", new string[0], DisplayName = "(10) no StartPort")]
    [DataRow("--StartPort", new[] { "--StartPort" }, DisplayName = "(11) StartPort last")]
    [DataRow("--StartPort", new[] { "--StartPort", "" }, DisplayName = "(12) empty StartPort")]
    [DataRow("--StartPort", new[] { "--StartPort", "--RealTime" }, DisplayName = "(13) StartPort before RealTime")]
    [DataRow("--StartPort", new[] { "--StartPort", "abc" }, DisplayName = "(14) StartPort abc")]
    [DataRow("--StartPort", new[] { "--StartPort", "1.5" }, DisplayName = "(15) StartPort 1.5")]
    [DataRow("--StartPort", new[] { "--StartPort", "0" }, DisplayName = "(16) StartPort 0")]
    [DataRow("--StartPort", new[] { "--StartPort", "-1" }, DisplayName = "(17) StartPort -1")]
    [DataRow("--StartPort", new[] { "--StartPort", "65531" }, DisplayName = "(18) StartPort 65531")]
    public void InvalidPortArgumentsAreRejectedByName(string name, string[] given)
    {
        var other = name == "--GamePort" ? "--StartPort" : "--GamePort";

        var exception = Assert.ThrowsExactly<ArgumentException>(
            () => Sc2LadderArguments.Parse([other, "100", .. given]));

        Console.WriteLine(exception.Message);
        Assert.Contains(name, exception.Message);
        Assert.DoesNotContain(other, exception.Message);
    }

    [TestMethod]
    [Timeout(60_000)]
    [DataRow("--GamePort", 1, DisplayName = "(1) GamePort 1")]
    [DataRow("--GamePort", 65535, DisplayName = "(2) GamePort 65535")]
    [DataRow("--StartPort", 1, DisplayName = "(3) StartPort 1")]
    [DataRow("--StartPort", 65530, DisplayName = "(4) StartPort 65530")]
    public void PortRangeEndsAreAccepted(string name, int port)
    {
        var other = name == "--GamePort" ? "--StartPort" : "--GamePort";

        var arguments = Sc2LadderArguments.Parse([other, "100", name, $"{port}"]);

        Assert.AreEqual(port, name == "--GamePort" ? arguments.GamePort : arguments.StartPort);
    }
}
