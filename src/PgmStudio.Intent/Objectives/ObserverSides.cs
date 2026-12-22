using PgmStudio.Geom;

namespace PgmStudio.Intent;

/// <summary>Which way an observer stand faces.</summary>
public static class ObserverSides
{
    /// <summary>The sides of the pad that carry a holder, and the yaw that replaces the stated one.</summary>
    /// <param name="anchorX">The integer corner the pad is anchored on, X.</param>
    /// <param name="anchorZ">The same corner's Z.</param>
    /// <param name="yaw">The yaw the observer was stated with, in degrees.</param>
    /// <param name="fold">The board's symmetry.</param>
    /// <param name="teamSpawns">Every team spawn's team and point.</param>
    public static (IReadOnlyList<Side> Sides, double? Yaw) Of(
        int anchorX, int anchorZ, double yaw, Fold fold,
        IReadOnlyList<(string Team, double X, double Z)> teamSpawns)
    {
        if (fold.Order == 1) return ([Heading.SideOf(yaw)], null);
        if (!fold.HoldsNear(anchorX, anchorZ, reach: 1))
        {
            var side = Sides.Toward((anchorX, anchorZ), (fold.CenterX, fold.CenterZ));
            return ([side], YawToward(side));
        }

        var teams = teamSpawns.GroupBy(spawn => spawn.Team).ToList();
        if (teams.Count != 2) return (Sides.All, null);
        var (one, other) = (teams[0].First(), teams[1].First());
        return (Sides.Toward((one.X, one.Z), (other.X, other.Z)).AlongX() ? [Side.North, Side.South] : [Side.West, Side.East], null);
    }

    // Minecraft's yaw: 0 looks south and 90 west.
    private static double YawToward(Side side) => side switch
    {
        Side.South => 0,
        Side.West => 90,
        Side.North => 180,
        _ => 270,
    };
}
