using PgmStudio.Analysis.Playability;
using PgmStudio.Analysis.Scan;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm;

namespace PgmStudio.Analysis.Tests;

/// <summary>The walk over a board of solid runs under the block rules of its document.</summary>
internal static class BoardGround
{
    /// <summary>The ground of <paramref name="data"/> over a grid, or over its regions and its runs where none is given.</summary>
    public static WalkGround Of(Dictionary<string, object?> data, List<(int X, int Z, int YFloor, int YTopCourse)> runs,
        ColumnRect? over = null)
    {
        var index = new SegmentIndex(runs);
        var grid = over ?? Editability.RegionBbox(data, 16).Around(ColumnRect.Around(index.OccupiedColumns()).Grown(16));
        var edit = Editability.Compute(data, index.Y0Columns(), grid, occupied: index.OccupiedColumns());
        return WalkGround.OfBuilt(runs, [], edit.BridgeableCells());
    }
}
