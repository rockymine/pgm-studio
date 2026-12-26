namespace PgmStudio.Client.Components;

/// <summary>
/// How far players dig under a core before its lava leaks, for the client; <c>CoreDigDepthDriftTests</c> holds
/// it to <c>ObjectiveDefaults.DigDepth</c>.
/// </summary>
public static class CoreDig
{
    /// <summary>Blocks to dig under a core with this leak and height.</summary>
    public static int Depth(int leak, int over) => Math.Max(0, leak + 1 - over);
}
