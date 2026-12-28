using System.Globalization;

namespace SC2AICommander.Api;

/// <summary>The arguments a ladder starts a bot with.</summary>
public sealed record Sc2LadderArguments
{
    // StartPort + 5 is the last port of a game, so the highest start port leaves room for it.
    private const int HighestPort = 65535;
    private const int HighestStartPort = HighestPort - 5;

    private Sc2LadderArguments(string ladderServer, int gamePort, int startPort, string? opponentId, bool realtime)
    {
        LadderServer = ladderServer;
        GamePort = gamePort;
        StartPort = startPort;
        OpponentId = opponentId;
        Realtime = realtime;
    }

    /// <summary>The host to connect to, <c>--LadderServer</c>.</summary>
    public string LadderServer { get; }

    /// <summary>The port to connect to, <c>--GamePort</c>.</summary>
    public int GamePort { get; }

    /// <summary>The number the ports of the game are counted from, <c>--StartPort</c>.</summary>
    public int StartPort { get; }

    /// <summary>Tells the opponents apart, <c>--OpponentId</c>. Null when the ladder gave none.</summary>
    public string? OpponentId { get; }

    /// <summary>Whether <c>--RealTime</c> is there.</summary>
    public bool Realtime { get; }

    /// <summary>
    /// Reads the arguments of the program, one text each. A name and its value are two arguments, and an argument
    /// that starts with <c>--</c> is never a value. Arguments that are not known are ignored.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// <c>--GamePort</c> or <c>--StartPort</c> is missing or not a number in its range. The message names it.
    /// </exception>
    public static Sc2LadderArguments Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return new Sc2LadderArguments(
            ValueOf(args, "--LadderServer") ?? "127.0.0.1",
            PortOf(args, "--GamePort", HighestPort),
            PortOf(args, "--StartPort", HighestStartPort),
            ValueOf(args, "--OpponentId"),
            args.Contains("--RealTime"));
    }

    // The value after the last place the name is at. Null when there is no name, or no value there.
    private static string? ValueOf(IReadOnlyList<string> args, string name)
    {
        for (var i = args.Count - 1; i >= 0; i--)
        {
            if (args[i] == name)
            {
                var value = i + 1 < args.Count ? args[i + 1] : "";
                return value.Length == 0 || value.StartsWith("--", StringComparison.Ordinal) ? null : value;
            }
        }

        return null;
    }

    private static int PortOf(IReadOnlyList<string> args, string name, int highest) =>
        int.TryParse(ValueOf(args, name), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var port)
        && port >= 1
        && port <= highest
            ? port
            : throw new ArgumentException($"{name} must be a whole number from 1 to {highest}.", nameof(args));
}
