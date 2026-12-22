using PgmStudio.Analysis.Playability;
using PgmStudio.Analysis.Scan;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm;

namespace PgmStudio.Analysis.Tests;

/// <summary>The walk over a scanned board under the block rules of its document.</summary>
internal static class ScannedGround
{
    /// <summary>The ground of <paramref name="data"/> over a grid, or over its regions and its scan where none is given.</summary>
    public static WalkGround Of(Dictionary<string, object?> data, SegmentIndex? segments, ColumnRect? over = null)
    {
        var grid = over ?? WorldWalk.Around(Editability.RegionBbox(data, 16), segments, 16);
        var edit = Editability.Compute(data, segments?.Y0Columns(), grid, floorMarks: segments?.FloorMarks, occupied: segments?.OccupiedColumns());
        return WorldWalk.Ground(segments, grid, edit.BreakableAt, edit.BridgeableCells());
    }
}
