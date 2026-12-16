using PgmStudio.Geom;
using PgmStudio.Pgm.Compose;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Compose;

/// <summary>
/// Layout coverage across composed boards: every piece a composed board lays must be fully covered by the
/// compiled layout's shapes at that piece's surface. A shape dropped by the union (a disjoint same-surface
/// patch, say) leaves a terrain hole this test detects before the rasterizer or the export gate does.
/// </summary>
public sealed class ComposedSketchCoverageTests
{
    [Test]
    [Arguments(8)]
    [Arguments(12)]
    [Arguments(20)]
    public async Task Every_pieces_footprint_is_covered_by_a_shape_at_its_surface(int players)
    {
        var failures = new List<string>();
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var stages = Composer.ComposeStages(new ComposeRequest(players, seed: seed));
            var shapes = SketchLayout.Stack(ComposedSketch.Of(stages).Layout)[0].Shapes;
            var plan = stages.Plan;

            foreach (var piece in plan.Pieces)
            {
                var surface = piece.Surface ?? plan.Surface;
                var rect = new ColumnRect(piece.Rect.X * plan.Cell, piece.Rect.Z * plan.Cell,
                    (piece.Rect.X + piece.Rect.Width) * plan.Cell, (piece.Rect.Z + piece.Rect.Height) * plan.Cell);
                var atSurface = shapes.Where(s => s.Height == surface && s.Operation == "add").ToList();
                var covered = true;
                for (var x = rect.MinX; x < rect.MaxX && covered; x++)
                    for (var z = rect.MinZ; z < rect.MaxZ && covered; z++)
                        covered = atSurface.Any(s => Polygon.PointInRing(x + 0.5, z + 0.5, s.Vertices!));
                if (!covered) failures.Add($"seed {seed}: piece '{piece.Id}' at surface {surface} not covered");
            }
        }

        await Assert.That(failures).IsEmpty();
    }
}
