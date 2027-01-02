using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Builder;

/// <summary>What is said of a whole stage once its last piece is built.</summary>
public static class StageAnswers
{
    /// <summary>What is said of the game pieces: moved monuments.</summary>
    public static IEnumerable<Finding> OfGamePieces(BuildSite site) => MovedMonuments(site);

    /// <summary>The capture points whose pad or sky marker holds no block that takes a team's colour.</summary>
    public static IEnumerable<Finding> CapturePointsShowColour(VoxelWorld world, Standing standing)
    {
        foreach (var point in standing.Intent.ControlPoints ?? [])
            foreach (var (region, box) in new[] { ("capture pad", standing.PadOf(point)), ("goal marker", standing.MarkerOf(point)) })
            {
                if (box is not { } display || display.Blocks().Any(at => BlockRead.Of(world, at.X, at.Y, at.Z).Is(BlockTag.Recoloured))) continue;
                yield return new Finding(ObjectiveRules.PointNeverChangesColour,
                    $"the {region} of the control point from ({display.MinX}, {display.MinZ}) "
                    + $"to ({display.LastX}, {display.LastZ}) has no block that takes the team colour",
                    Severity.Complaint, Field: "control_points",
                    Subjects: point.Name.Length > 0 ? [point.Name] : null) { Blocks = FoundBlocks.Of([.. display.Blocks()]) };
            }
    }

    /// <summary>The visible armour stands whose feet or chest are in a full block.</summary>
    public static IEnumerable<Finding> FiguresInBlocks(VoxelWorld world) =>
        from figure in Contents.Figures(world)
        let shown = StandEntities.Shows(figure)
        where shown is not null
        let column = shown.Value.Column
        let feet = shown.Value.Feet
        let held = Enumerable.Range(feet, shown.Value.Head - feet + 1).Where(y => y is >= 0 and < VoxelWorld.MaxHeight
            && BlockRead.Of(world, column.X, y, column.Z).Is(BlockTag.Full)).ToList()
        where held.Count > 0
        select new Finding(DressingRules.FigureInBlock,
            $"an armour stand at ({column.X}, {feet}, {column.Z}) stands inside a full block", Severity.Complaint, Field: "stands")
        { Blocks = FoundBlocks.Of([(column.X, held[0], column.Z)]) };

    /// <summary>The pieces of the sketch that share courses with a piece built on their columns.</summary>
    public static IEnumerable<Finding> PiecesInStamps(BuildSite site)
    {
        var spans = TerrainBuilder.SpansOf(site.Ground.Columns, site.Ground.PieceLayers);
        var clear = HeightDifference.AtLeast(site.Log, 1);
        return from layer in site.Ground.PieceLayers
               let piece = site.Ground.DrawnPieces.First(piece => piece.Layers.Contains(layer))
               where site.Terrain.SurfaceByLayer.ContainsKey(layer)
               from cell in site.Terrain.SurfaceByLayer[layer].Keys
               let stamp = StampAt(site, clear, cell)
               where stamp is not null && SharesACourse(site, cell, spans.GetValueOrDefault((layer, cell.X, cell.Z)) ?? [])
               group (cell.X, site.Terrain.SurfaceByLayer[layer][cell], cell.Z) by (Piece: piece.Id, stamp.Value.Kind, stamp.Value.Unit) into shared
               orderby shared.Count() descending
               select new Finding(SketchRules.PieceInBuilt,
                   $"piece '{shared.Key.Piece}' and {shared.Key.Kind} '{shared.Key.Unit}' share the courses of {shared.Count()} "
                   + $"column{(shared.Count() == 1 ? "" : "s")}, first at ({shared.First().X}, {shared.First().Z})",
                   Severity.Complaint, Subjects: [shared.Key.Piece, shared.Key.Unit]) { Blocks = FoundBlocks.Of([.. shared]) };
    }

    private static PieceId? StampAt(BuildSite site, IReadOnlySet<PieceId> clear, Column cell) =>
        site.Log.StackAt(cell.X, cell.Z).Select(held => (PieceId?)held.Piece)
            .LastOrDefault(piece => piece is { Built: true, Kind: not PieceKinds.Observer } owner && !site.Ground.DrawnPieceIds.Contains(owner) && !clear.Contains(owner));

    private static bool SharesACourse(BuildSite site, Column cell, IReadOnlyList<(int Floor, int Top)> spans)
    {
        if (spans.Count == 0 || !site.Terrain.Ground.TryGetValue(cell, out var ground)) return false;
        var top = ground;
        while (site.Log.BlockAt(cell.X, top, cell.Z) is { Piece.Kind: not PieceKinds.Flora }) top++;
        return spans.Any(span => span.Floor <= top && ground < span.Top);
    }

    private static IEnumerable<Finding> MovedMonuments(BuildSite site)
    {
        foreach (var wool in site.Map.Intent.Wools ?? [])
            foreach (var stated in wool.Monuments.Where(monument => monument.Placed))
                if (site.Standing.MonumentsOf(wool).FirstOrDefault(monument => monument.Team == stated.Team) is { Location: var carried }
                    && Cell(stated.Location) != Cell(carried))
                    yield return new Finding(ObjectiveRules.MonumentDerived,
                        $"wool monument of '{stated.Team}' on the wool of '{wool.Owner}' is authored at "
                        + $"{Cell(stated.Location)} and built at ({carried.X}, {carried.Y}, {carried.Z})",
                        Severity.Complaint, Subjects: [wool.Owner]) { Blocks = FoundBlocks.Of([Cell(carried)]) };

        static BlockPlace Cell(Pt at) => (Column.AxisHolding(at.X), Column.AxisHolding(at.Y), Column.AxisHolding(at.Z));
    }
}
