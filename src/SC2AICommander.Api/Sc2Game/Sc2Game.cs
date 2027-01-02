using System.Diagnostics;
using Google.Protobuf.Collections;
using SC2APIProtocol;

namespace SC2AICommander.Api;

/// <summary>
/// A joined game as one of its players sees it. It uses the client it was given: it neither starts or ends SC2 nor
/// closes that client. Advancing, saving and leaving are not to be called while one of them is still running.
/// </summary>
public sealed class Sc2Game
{
    // How long a realtime advance rests between two observations: less than the about 45 ms of a game loop.
    private static readonly TimeSpan ObservationInterval = TimeSpan.FromMilliseconds(10);

    private static readonly TimeSpan BotMatchOpponentTimeout = TimeSpan.FromSeconds(120);

    private readonly bool _realtime;
    private readonly int _stepSize;

    // Null when the requests of an advance have the time limit of the client.
    private readonly TimeSpan? _opponentTimeout;

    // The game loop of the observation the last advance returned. A realtime advance counts from it.
    private uint _lastLoop;

    // What realtime advances have observed and not returned yet. It stays when an advance ends without returning.
    private readonly OneTimeEvents _unreturned = new();

    private bool _isLeft;

    private Sc2Game(Sc2Client client, uint playerId, bool realtime, int stepSize, TimeSpan? opponentTimeout)
    {
        Client = client;
        PlayerId = playerId;
        _realtime = realtime;
        _stepSize = stepSize;
        _opponentTimeout = opponentTimeout;
    }

    /// <summary>The client the game was joined with, for other requests between advances.</summary>
    public Sc2Client Client { get; }

    /// <summary>The number of this player in the game.</summary>
    public uint PlayerId { get; }

    /// <summary>The result of every player. Null until an advance has seen the game end.</summary>
    public IReadOnlyList<PlayerResult>? Results { get; private set; }

    /// <summary>The result of this player, when <see cref="Results"/> are there.</summary>
    public Result? Result => Results?.FirstOrDefault(result => result.PlayerId == PlayerId)?.Result;

    /// <summary>Creates a game against the built-in AI and joins it.</summary>
    /// <exception cref="Sc2ClientException">A request failed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A race, the difficulty or the build is not one to play with, or the step size is not positive.
    /// </exception>
    /// <exception cref="OperationCanceledException">Canceled. SC2 still runs a request it has received.</exception>
    /// <exception cref="ObjectDisposedException">The client is closed.</exception>
    public static async Task<Sc2Game> CreateAgainstComputerAsync(
        Sc2Client client,
        Sc2GameSettings settings,
        Sc2PlayerOptions player,
        Sc2ComputerOpponent opponent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(settings);
        ThrowIfInvalid(player, nameof(player));
        ThrowIfInvalid(opponent, nameof(opponent));

        var limit = CallLimit.StartingNow(null);
        var computer = new PlayerSetup
        {
            Type = PlayerType.Computer,
            Race = opponent.Race,
            Difficulty = opponent.Difficulty,
            AiBuild = opponent.Build,
        };
        await SendAsync(client, CreateGameRequest(settings, computer), limit, cancellationToken).ConfigureAwait(false);
        return await JoinAsync(
            client, JoinGameRequest(player.Race), settings.Realtime, player.StepSize, limit, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a game for two players on the first SC2 and joins both, each with its own SC2 on this computer. When
    /// this fails, times out or is canceled, the two SC2 may be left waiting for a join, so the caller ends them.
    /// </summary>
    /// <param name="opponentTimeout">
    /// The time creating and joining, and every advance of the two games, may wait for the other side. Null is 120
    /// seconds.
    /// </param>
    /// <returns>The game of the first client and the game of the second one.</returns>
    /// <exception cref="Sc2ClientException">A request failed or the opponent timeout passed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A race is not one to play with, or a step size or the opponent timeout is not positive.
    /// </exception>
    /// <exception cref="OperationCanceledException">Canceled. SC2 still runs a request it has received.</exception>
    /// <exception cref="ObjectDisposedException">A client is closed.</exception>
    public static async Task<(Sc2Game First, Sc2Game Second)> CreateBotMatchAsync(
        Sc2Client firstClient,
        Sc2Client secondClient,
        Sc2GameSettings settings,
        Sc2PlayerOptions first,
        Sc2PlayerOptions second,
        TimeSpan? opponentTimeout = null,
        CancellationToken cancellationToken = default)
    {
        var limit = CallLimit.StartingNow(opponentTimeout ?? BotMatchOpponentTimeout);
        ArgumentNullException.ThrowIfNull(firstClient);
        ArgumentNullException.ThrowIfNull(secondClient);
        ArgumentNullException.ThrowIfNull(settings);
        ThrowIfInvalid(first, nameof(first));
        ThrowIfInvalid(second, nameof(second));
        ThrowIfNotPositive(limit.Total, nameof(opponentTimeout));

        // Held until this call is over: by then SC2 has opened them, or there is no game.
        using var ports = GamePorts.Reserve();
        var create = CreateGameRequest(settings, new PlayerSetup { Type = PlayerType.Participant });
        await SendAsync(firstClient, create, limit, cancellationToken).ConfigureAwait(false);

        // SC2 answers a join when both sides have joined, so the two are sent together.
        using var abandon = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task<Sc2Game> Join(Sc2Client client, Sc2PlayerOptions player) => JoinAsync(
            client,
            JoinGameRequest(player.Race, ports.ServerPorts, ports.ClientPorts),
            settings.Realtime,
            player.StepSize,
            limit,
            abandon.Token);
        var joiningFirst = Join(firstClient, first);
        var joiningSecond = Join(secondClient, second);

        var ended = await Task.WhenAny(joiningFirst, joiningSecond).ConfigureAwait(false);
        if (!ended.IsCompletedSuccessfully)
        {
            // The other side would wait for a player that is not coming.
            await abandon.CancelAsync().ConfigureAwait(false);
            await ((Task)Task.WhenAll(joiningFirst, joiningSecond))
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (ended.IsCanceled)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            await ended.ConfigureAwait(false);
        }

        return (await joiningFirst.ConfigureAwait(false), await joiningSecond.ConfigureAwait(false));
    }

    /// <summary>Joins the game a ladder has created.</summary>
    /// <param name="client">
    /// Connected to <see cref="Sc2LadderArguments.LadderServer"/> and <see cref="Sc2LadderArguments.GamePort"/>.
    /// </param>
    /// <param name="opponentTimeout">
    /// The time joining, and every advance of the game, may wait for the opponent. Null is no limit.
    /// </param>
    /// <exception cref="Sc2ClientException">The request failed or the opponent timeout passed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The race is not one to play with, or the step size or the opponent timeout is not positive.
    /// </exception>
    /// <exception cref="OperationCanceledException">Canceled. SC2 still runs a request it has received.</exception>
    /// <exception cref="ObjectDisposedException">The client is closed.</exception>
    public static async Task<Sc2Game> JoinLadderAsync(
        Sc2Client client,
        Sc2LadderArguments arguments,
        Sc2PlayerOptions player,
        TimeSpan? opponentTimeout = null,
        CancellationToken cancellationToken = default)
    {
        var limit = CallLimit.StartingNow(opponentTimeout ?? Timeout.InfiniteTimeSpan);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(arguments);
        ThrowIfInvalid(player, nameof(player));
        ThrowIfNotPositive(limit.Total, nameof(opponentTimeout));

        var join = JoinGameRequest(
            player.Race,
            new PortSet { GamePort = arguments.StartPort + 2, BasePort = arguments.StartPort + 3 },
            new PortSet { GamePort = arguments.StartPort + 4, BasePort = arguments.StartPort + 5 });
        return await JoinAsync(client, join, arguments.Realtime, player.StepSize, limit, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Advances the game once and returns the observation after it. In step mode the game is stepped by the step
    /// size. A realtime game runs on its own, and this waits until it is the step size past the observation of the
    /// advance before. A game that has ended gives its results instead, which are then in <see cref="Results"/>.
    /// The observation of a realtime advance also has the actions, action errors, chat, dead units and alerts of the
    /// observations that were made while waiting, and of those that advances before it received and ended without
    /// returning.
    /// </summary>
    /// <exception cref="Sc2GameException">The results are already there, or the game was left.</exception>
    /// <exception cref="Sc2ClientException">A request failed or the opponent timeout passed.</exception>
    /// <exception cref="OperationCanceledException">Canceled. SC2 still runs a request it has received.</exception>
    /// <exception cref="ObjectDisposedException">The client is closed.</exception>
    public async Task<ResponseObservation> AdvanceAsync(CancellationToken cancellationToken = default)
    {
        var limit = CallLimit.StartingNow(_opponentTimeout);
        if (Results is not null)
        {
            throw new Sc2GameException(Sc2GameFailure.GameEnded, "The game has ended.");
        }

        ThrowIfLeft();
        var observation = _realtime
            ? await AdvanceInRealtimeAsync(limit, cancellationToken).ConfigureAwait(false)
            : await AdvanceByStepAsync(limit, cancellationToken).ConfigureAwait(false);
        if (observation.PlayerResult.Count > 0)
        {
            Results = Array.AsReadOnly(observation.PlayerResult.Select(result => result.Clone()).ToArray());
        }

        _lastLoop = observation.Observation?.GameLoop ?? _lastLoop;
        return observation;
    }

    /// <summary>
    /// Saves the replay of the game so far to a file, making the directories it needs. A file that is there already
    /// is not replaced, and a save that fails leaves no file. The request has the time limit of the client.
    /// </summary>
    /// <param name="path">The file. A relative path is one from the current directory.</param>
    /// <exception cref="Sc2GameException">
    /// The game was left, there already is a file, or the file could not be written.
    /// </exception>
    /// <exception cref="Sc2ClientException">The request failed.</exception>
    /// <exception cref="OperationCanceledException">Canceled. SC2 still runs a request it has received.</exception>
    /// <exception cref="ObjectDisposedException">The client is closed.</exception>
    public async Task SaveReplayAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(path);
        ThrowIfLeft();
        var file = ReplayFile.At(path);
        var response = await Client
            .SendAsync(new Request { SaveReplay = new RequestSaveReplay() }, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        await file.WriteAsync(response.SaveReplay.Data.Memory, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Leaves the game, so that SC2 can have a new one. Does nothing when the game was left before. The request has
    /// the time limit of the client. A leave that is canceled or times out after the request went out counts as
    /// left.
    /// </summary>
    /// <exception cref="Sc2ClientException">The request failed.</exception>
    /// <exception cref="OperationCanceledException">Canceled. SC2 still runs a request it has received.</exception>
    /// <exception cref="ObjectDisposedException">The client is closed.</exception>
    public async Task LeaveAsync(CancellationToken cancellationToken = default)
    {
        if (_isLeft)
        {
            return;
        }

        try
        {
            await Client
                .SendAsync(new Request { LeaveGame = new RequestLeaveGame() }, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception e) when (
            e is OperationCanceledException or Sc2ClientException { Failure: Sc2ClientFailure.Timeout }
            && Sc2Client.WasSent(e))
        {
            // SC2 has the request and will run it, so it must not be sent into the next game.
            _isLeft = true;
            throw;
        }

        _isLeft = true;
    }

    private void ThrowIfLeft()
    {
        if (_isLeft)
        {
            throw new Sc2GameException(Sc2GameFailure.GameLeft, "The game was left.");
        }
    }

    private async Task<ResponseObservation> AdvanceByStepAsync(CallLimit limit, CancellationToken cancellationToken)
    {
        var step = new Request { Step = new RequestStep { Count = (uint)_stepSize } };
        try
        {
            await SendAsync(Client, step, limit, cancellationToken).ConfigureAwait(false);
        }
        catch (Sc2ClientException e) when (e is
        {
            Failure: Sc2ClientFailure.RequestFailed or Sc2ClientFailure.NotAllowedInStatus,
            Status: Status.Ended,
        })
        {
            // There is nothing left to step, and the observation has the results.
        }

        return await ObserveAsync(limit, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ResponseObservation> AdvanceInRealtimeAsync(CallLimit limit, CancellationToken cancellationToken)
    {
        var target = (ulong)_lastLoop + (uint)_stepSize;
        while (true)
        {
            var observation = await ObserveAsync(limit, cancellationToken).ConfigureAwait(false);
            if (observation.PlayerResult.Count > 0 || observation.Observation?.GameLoop >= target)
            {
                _unreturned.MoveInto(observation);
                return observation;
            }

            _unreturned.Add(observation);
            await Task.Delay(ObservationInterval, cancellationToken)
                .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    private async Task<ResponseObservation> ObserveAsync(CallLimit limit, CancellationToken cancellationToken)
    {
        var request = new Request { Observation = new RequestObservation() };
        var response = await SendAsync(Client, request, limit, cancellationToken).ConfigureAwait(false);
        return response.Observation;
    }

    private static void ThrowIfInvalid(Sc2PlayerOptions player, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(player, parameterName);
        ThrowIfNotPlayable(player.Race, parameterName);
        if (player.StepSize <= 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, player.StepSize, "The step size must be positive.");
        }
    }

    private static void ThrowIfInvalid(Sc2ComputerOpponent opponent, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(opponent, parameterName);
        ThrowIfNotPlayable(opponent.Race, parameterName);
        if (!Enum.IsDefined(opponent.Difficulty))
        {
            throw new ArgumentOutOfRangeException(parameterName, opponent.Difficulty, "No such difficulty.");
        }

        if (!Enum.IsDefined(opponent.Build))
        {
            throw new ArgumentOutOfRangeException(parameterName, opponent.Build, "No such build.");
        }
    }

    private static void ThrowIfNotPlayable(Race race, string parameterName)
    {
        if (race is not (Race.Terran or Race.Zerg or Race.Protoss or Race.Random))
        {
            throw new ArgumentOutOfRangeException(parameterName, race, "Not a race to play with.");
        }
    }

    private static void ThrowIfNotPositive(TimeSpan? opponentTimeout, string parameterName)
    {
        if (opponentTimeout is { } limit && limit <= TimeSpan.Zero && limit != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(parameterName, limit, "The time limit must be positive or infinite.");
        }
    }

    // A game has two players: the one of this program and the other one.
    private static Request CreateGameRequest(Sc2GameSettings settings, PlayerSetup other) => new()
    {
        CreateGame = new RequestCreateGame
        {
            LocalMap = new LocalMap { MapPath = settings.MapPath },
            PlayerSetup = { new PlayerSetup { Type = PlayerType.Participant }, other },
            Realtime = settings.Realtime,
        },
    };

    private static Request JoinGameRequest(Race race) => new()
    {
        JoinGame = new RequestJoinGame
        {
            Race = race,
            Options = new InterfaceOptions { Raw = true, Score = true, ShowCloaked = true, ShowBurrowedShadows = true },
        },
    };

    // In a game between two programs, both sides join with the same ports.
    private static Request JoinGameRequest(Race race, PortSet serverPorts, PortSet clientPorts)
    {
        var request = JoinGameRequest(race);
        request.JoinGame.ServerPorts = serverPorts;
        request.JoinGame.ClientPorts.Add(clientPorts);
        return request;
    }

    private static async Task<Sc2Game> JoinAsync(
        Sc2Client client,
        Request join,
        bool realtime,
        int stepSize,
        CallLimit limit,
        CancellationToken cancellationToken)
    {
        var response = await SendAsync(client, join, limit, cancellationToken).ConfigureAwait(false);
        return new Sc2Game(client, response.JoinGame.PlayerId, realtime, stepSize, limit.Total);
    }

    // With a limit, a request gets what is left of it, and none is sent once nothing is left.
    private static async Task<Response> SendAsync(
        Sc2Client client, Request request, CallLimit limit, CancellationToken cancellationToken)
    {
        var left = limit.Total;
        if (left is { } total && total != Timeout.InfiniteTimeSpan)
        {
            left = total - Stopwatch.GetElapsedTime(limit.CalledAt);
            if (left <= TimeSpan.Zero)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new Sc2ClientException(
                    Sc2ClientFailure.Timeout, "The opponent was not waited for any longer.", client.Status);
            }
        }

        return await client.SendAsync(request, left, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// What SC2 puts in one observation only, gathered from the observations an advance does not return.
    /// </summary>
    private sealed class OneTimeEvents
    {
        private readonly RepeatedField<SC2APIProtocol.Action> _actions = [];
        private readonly RepeatedField<ActionError> _actionErrors = [];
        private readonly RepeatedField<ChatReceived> _chat = [];
        private readonly RepeatedField<ulong> _deadUnits = [];
        private readonly RepeatedField<Alert> _alerts = [];
        private bool _isEmpty = true;

        public void Add(ResponseObservation observation)
        {
            _isEmpty = false;
            _actions.Add(observation.Actions);
            _actionErrors.Add(observation.ActionErrors);
            _chat.Add(observation.Chat);
            _deadUnits.Add(observation.Observation?.RawData?.Event?.DeadUnits ?? []);
            _alerts.Add(observation.Observation?.Alerts ?? []);
        }

        /// <summary>
        /// Makes the observation hold what was gathered and then what it has itself, and keeps none of it.
        /// </summary>
        public void MoveInto(ResponseObservation last)
        {
            if (_isEmpty)
            {
                return;
            }

            Add(last);
            Replace(last.Actions, _actions);
            Replace(last.ActionErrors, _actionErrors);
            Replace(last.Chat, _chat);
            if (_alerts.Count > 0)
            {
                Replace((last.Observation ??= new Observation()).Alerts, _alerts);
            }

            if (_deadUnits.Count > 0)
            {
                var raw = (last.Observation ??= new Observation()).RawData ??= new ObservationRaw();
                Replace((raw.Event ??= new Event()).DeadUnits, _deadUnits);
            }

            Clear();
        }

        private void Clear()
        {
            _actions.Clear();
            _actionErrors.Clear();
            _chat.Clear();
            _deadUnits.Clear();
            _alerts.Clear();
            _isEmpty = true;
        }

        private static void Replace<T>(RepeatedField<T> field, RepeatedField<T> values)
        {
            field.Clear();
            field.Add(values);
        }
    }

    /// <summary>The time one call may take, counted from when it was made.</summary>
    /// <param name="Total">Null when every request has the time limit of the client.</param>
    /// <param name="CalledAt">The <see cref="Stopwatch"/> timestamp of the call.</param>
    private readonly record struct CallLimit(TimeSpan? Total, long CalledAt)
    {
        public static CallLimit StartingNow(TimeSpan? total) => new(total, Stopwatch.GetTimestamp());
    }
}
