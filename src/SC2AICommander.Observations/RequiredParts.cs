using SC2APIProtocol;

namespace SC2AICommander.Observations;

/// <summary>Rejects game information and observations a game state cannot be made from.</summary>
internal static class RequiredParts
{
    public static void CheckGameInfo(ResponseGameInfo gameInfo, uint playerId)
    {
        const string Name = nameof(gameInfo);
        Require(
            gameInfo.PlayerInfo.Count == 2 && gameInfo.PlayerInfo.Count(player => player.PlayerId == playerId) == 1,
            $"The players must be player {playerId} and one opponent.", Name);
        var start = gameInfo.StartRaw;
        Require(start is not null, "start_raw is missing.", Name);
        Require(start!.MapSize is not null, "start_raw.map_size is missing.", Name);
        Require(start.PlayableArea is { P0: not null, P1: not null }, "start_raw.playable_area is missing.", Name);
        CheckGrid(start.PathingGrid, start.MapSize!, 1, "start_raw.pathing_grid", Name);
        CheckGrid(start.PlacementGrid, start.MapSize!, 1, "start_raw.placement_grid", Name);
        CheckGrid(start.TerrainHeight, start.MapSize!, 8, "start_raw.terrain_height", Name);
    }

    public static void CheckObservation(ResponseObservation observation, Size2DI mapSize)
    {
        const string Name = nameof(observation);
        Require(observation.PlayerResult.Count == 0, "The game has ended.", Name);
        var current = observation.Observation;
        Require(current is not null, "observation is missing.", Name);
        Require(current!.HasGameLoop, "observation.game_loop is missing.", Name);
        Require(current.PlayerCommon is not null, "observation.player_common is missing.", Name);
        Require(current.Score?.ScoreDetails is not null, "observation.score.score_details is missing.", Name);
        Require(current.RawData is not null, "observation.raw_data is missing.", Name);
        var mapState = current.RawData!.MapState;
        Require(mapState is not null, "observation.raw_data.map_state is missing.", Name);
        CheckGrid(mapState!.Visibility, mapSize, 8, "map_state.visibility", Name);
        CheckGrid(mapState.Creep, mapSize, 1, "map_state.creep", Name);
    }

    // Data too short for the cells counts as a different size.
    private static void CheckGrid(
        ImageData? image, Size2DI mapSize, int bitsPerPixel, string grid, string parameterName)
    {
        Require(image is not null, $"{grid} is missing.", parameterName);
        Require(
            image!.BitsPerPixel == bitsPerPixel,
            $"{grid} must have {bitsPerPixel} bits per cell.", parameterName);
        var bytes = (((long)mapSize.X * mapSize.Y * bitsPerPixel) + 7) / 8;
        Require(
            image.Size is { } size && size.X == mapSize.X && size.Y == mapSize.Y && image.Data.Length >= bytes,
            $"{grid} does not have the size of the map.", parameterName);
    }

    private static void Require(bool condition, string message, string parameterName)
    {
        if (!condition)
        {
            throw new ArgumentException(message, parameterName);
        }
    }
}
