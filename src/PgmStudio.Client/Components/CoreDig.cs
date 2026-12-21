namespace PgmStudio.Client.Components;

/// <summary>
/// How far players dig under a core before its lava leaks, for the client; <c>CoreDigDepthDriftTests</c> holds
/// it to <c>ObjectiveDefaults.DigDepth</c>.
/// </summary>
public static class CoreDig
{
    /// <summary>How far players must dig under a core with this <paramref name="leak"/> and
    /// <paramref name="floatBlocks"/>. Escaping lava free-falls to the first air cell over the terrain, which
    /// the float puts at <c>B − float</c>, and PGM's leak region is tested against the lava block's centre —
    /// so a block resting exactly at <c>B − leak</c> is half a block too high and the core leaks one course
    /// lower than the leak level reads.</summary>
    public static int Depth(int leak, int floatBlocks) => Math.Max(0, leak + 1 - floatBlocks);
}
