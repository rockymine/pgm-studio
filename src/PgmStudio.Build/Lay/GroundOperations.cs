using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Lay;

/// <summary>Builds the ground.</summary>
public static class GroundOperations
{
    /// <summary>Lays the whole ground, move by move.</summary>
    public static void Ground(BuildSite site, BuildGround ground) =>
        GroundSteps.Lay(site.Terrain, ground.Columns, ground.Moves, ground.DrawnPieces);
}
