namespace SC2AICommander.Replay;

/// <summary>What to do when no protocol matches the replay build exactly.</summary>
public enum BuildFallback
{
    None,
    NearestLower,
    Latest,
}
