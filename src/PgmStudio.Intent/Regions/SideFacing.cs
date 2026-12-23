using PgmStudio.Geom;

namespace PgmStudio.Intent;

/// <summary>A side as the way something standing there looks.</summary>
public static class SideFacing
{
    /// <summary>The yaw that looks out of the side, in [0, 360).</summary>
    public static double Yaw(this Side side)
    {
        var (dx, dz) = side.Outward();
        return Heading.FullTurn(Heading.YawTo(0, 0, dx, dz));
    }
}
