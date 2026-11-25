namespace SC2AICommander.Replay;

/// <summary>Maps details race text (English or Korean) to <see cref="Race"/>.</summary>
internal static class RaceNames
{
    public static Race Normalize(string text)
    {
        switch (text.Trim().ToUpperInvariant())
        {
            case "TERRAN":
            case "테란":
                return Race.Terran;
            case "ZERG":
            case "저그":
                return Race.Zerg;
            case "PROTOSS":
            case "프로토스":
                return Race.Protoss;
            case "RANDOM":
            case "무작위":
                return Race.Random;
            default:
                return Race.Unknown;
        }
    }
}
