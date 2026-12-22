using PgmStudio.Geom;

namespace PgmStudio.Minecraft.Movement;

/// <summary>How far open sky is from a target, and which places see it.</summary>
/// <param name="SkyWalk">The blocks walked to open sky, or null where none is reached.</param>
/// <param name="Sky">The nearest place under open sky, or null.</param>
/// <param name="Around">How many places lie within <see cref="Reach"/>.</param>
/// <param name="Hiders">The first block hiding the target from each unseeing place.</param>
public sealed record Outlook(int? SkyWalk, WalkPlace? Sky, int Around, IReadOnlyList<(int X, int Y, int Z)> Hiders)
{
    /// <summary>How far round a target the ground that sees it is counted, in blocks walked.</summary>
    public const int Reach = 48;

    /// <summary>The share of the places counted whose eye sees the target.</summary>
    public double Seen => Around == 0 ? 0 : (double)(Around - Hiders.Count) / Around;

    /// <summary>The outlook of a player walking from <paramref name="seat"/>, beside <paramref name="target"/>.</summary>
    /// <param name="stopsSight">Whether a block hides what lies behind it.</param>
    public static Outlook From(WalkPlace seat, WalkGround ground, BlockCuboid target, Func<int, int, int, bool> stopsSight, WalkAim aim)
    {
        (WalkPlace Place, WalkCost Cost)? sky = null;
        var around = 0;
        var hiders = new List<(int X, int Y, int Z)>();
        foreach (var (place, cost) in Walk.Field(seat, ground, aim))
        {
            if (ground.UnderSky(place) && (sky is not { } best || Nearer(cost, best.Cost, aim))) sky = (place, cost);
            if (cost.Distance > Reach) continue;
            around++;
            if (Sight.FirstBlocker(Sight.EyeAt(place.X, place.Y, place.Z), target, stopsSight) is { } hider) hiders.Add(hider);
        }
        return new Outlook(sky?.Cost.Distance, sky?.Place, around, hiders);
    }

    private static bool Nearer(WalkCost cost, WalkCost best, WalkAim aim) =>
        aim == WalkAim.Reach && cost.Blocks != best.Blocks ? cost.Blocks < best.Blocks : cost.Distance < best.Distance;
}
