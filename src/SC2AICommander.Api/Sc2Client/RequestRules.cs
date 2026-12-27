using System.Collections.Frozen;
using SC2APIProtocol;
using RequestCase = SC2APIProtocol.Request.RequestOneofCase;
using ResponseCase = SC2APIProtocol.Response.ResponseOneofCase;

namespace SC2AICommander.Api;

/// <summary>Which requests a status rules out, and which errors a response carries.</summary>
internal static class RequestRules
{
    private static readonly RequestCase[] BlockedWithoutGame =
    [
        RequestCase.RestartGame, RequestCase.LeaveGame, RequestCase.QuickSave, RequestCase.QuickLoad,
        RequestCase.GameInfo, RequestCase.Observation, RequestCase.Step, RequestCase.Action,
        RequestCase.ObsAction, RequestCase.Data, RequestCase.Query, RequestCase.SaveReplay,
        RequestCase.MapCommand, RequestCase.Debug,
    ];

    // Only what both the state table of sc2api.proto and SC2 itself refuse.
    private static readonly FrozenDictionary<Status, FrozenSet<RequestCase>> Blocked =
        new Dictionary<Status, FrozenSet<RequestCase>>
        {
            [Status.Launched] = BlockedWithoutGame.ToFrozenSet(),
            [Status.InitGame] = BlockedWithoutGame
                .Append(RequestCase.CreateGame)
                .Append(RequestCase.StartReplay)
                .ToFrozenSet(),
            [Status.InGame] = new[] { RequestCase.JoinGame }.ToFrozenSet(),
            [Status.InReplay] = new[]
            {
                RequestCase.JoinGame, RequestCase.RestartGame, RequestCase.Action, RequestCase.Debug,
                RequestCase.MapCommand, RequestCase.SaveReplay, RequestCase.QuickSave, RequestCase.QuickLoad,
            }.ToFrozenSet(),
            [Status.Ended] = new[]
            {
                RequestCase.JoinGame, RequestCase.Action, RequestCase.Step, RequestCase.MapCommand,
                RequestCase.QuickSave,
            }.ToFrozenSet(),
        }.ToFrozenDictionary();

    public static bool IsBlocked(Status status, RequestCase request) =>
        Blocked.TryGetValue(status, out var requests) && requests.Contains(request);

    /// <summary>
    /// The errors of a response, the error of its type first, and whether they mean the request failed. Errors
    /// next to a content without a type error are warnings.
    /// </summary>
    public static (bool Failed, IReadOnlyList<string> Errors) Judge(Response response)
    {
        var typeError = TypeError(response);
        IReadOnlyList<string> errors = typeError is null ? [.. response.Error] : [typeError, .. response.Error];
        var failed = typeError is not null
            || (response.ResponseCase == ResponseCase.None && response.Error.Count > 0);
        return (failed, errors);
    }

    private static string? TypeError(Response response) => response.ResponseCase switch
    {
        ResponseCase.CreateGame when response.CreateGame is { HasError: true } result =>
            Describe(result.Error, result.ErrorDetails),
        ResponseCase.JoinGame when response.JoinGame is { HasError: true } result =>
            Describe(result.Error, result.ErrorDetails),
        ResponseCase.RestartGame when response.RestartGame is { HasError: true } result =>
            Describe(result.Error, result.ErrorDetails),
        ResponseCase.StartReplay when response.StartReplay is { HasError: true } result =>
            Describe(result.Error, result.ErrorDetails),
        ResponseCase.MapCommand when response.MapCommand is { HasError: true } result =>
            Describe(result.Error, result.ErrorDetails),
        ResponseCase.ReplayInfo when response.ReplayInfo is { HasError: true } result =>
            Describe(result.Error, result.ErrorDetails),
        ResponseCase.SaveMap when response.SaveMap is { HasError: true } result => Describe(result.Error, ""),
        _ => null,
    };

    // A value the enum does not name is written as its number.
    private static string Describe<TError>(TError error, string details)
        where TError : struct, Enum =>
        details.Length == 0 ? error.ToString() : $"{error}: {details}";
}
