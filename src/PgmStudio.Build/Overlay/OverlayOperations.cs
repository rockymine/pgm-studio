using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Overlay;

/// <summary>Lays everything that covers the ground: flora, snow and strokes.</summary>
public static class OverlayOperations
{
    /// <summary>Lays a cover on the site and tells the props what it covered.</summary>
    public static void Lay(BuildSite site, GroundCover cover)
    {
        var piece = cover.Piece;
        if (piece.Shape is { } line && line.Centreline().Count > 0) site.Log.List(piece);
        var covered = Lay(site.World, site.Log, cover, site.Map.Fold.Canonical);
        if (piece.Settings is Dressing.PlacedProp) site.Dressing.Cover(piece, covered, cover.Part);
    }

    /// <summary>Lays a cover and answers the columns that took a block.</summary>
    /// <param name="world">The world it is laid in.</param>
    /// <param name="log">The log its step is appended to.</param>
    /// <param name="cover">What is laid.</param>
    /// <param name="sampleOf">The column whose noise a column shares.</param>
    public static IReadOnlyList<Column> Lay(VoxelWorld world, WorldProvenance log, GroundCover cover, Func<int, int, Column> sampleOf)
    {
        var laying = new Laying(world);
        var around = new MaskSurroundings(laying, sampleOf, Record: log);
        List<Column> covered = [.. cover.Cells.Where(cell => Covers(cover, around, laying, cell))];
        laying.Lay(log, BuildOperations.Overlay);
        return covered;
    }

    private static bool Covers(GroundCover cover, MaskSurroundings around, Laying laying, Column cell)
    {
        if (!cover.Ground.TryGetValue(cell, out var top) || top < 1) return false;
        var into = cover.Piece.Placement.Writes == Writes.Replace;
        var first = into ? top - 1 : StandingWater.In(laying, cell.X, top, cell.Z) is { Surface: var water } ? water + 1 : top;
        var position = new MaskPosition(cell, around.SampleOf(cell.X, cell.Z), top - 1, Around: around).At(first);
        if (!Mask.AllHold(cover.Masks, in position)) return false;
        if (cover.Entries.FirstOrDefault(entry => Mask.AllHold(entry.Masks, in position)) is not { } laid) return false;

        var blocks = laid.Material(position);
        var step = into ? -1 : 1;
        bool Fits(int course) => position.At(first + step * course) is { Y: >= 0 and < VoxelWorld.MaxHeight } at
            && (into || at.There.Id == Blocks.Air) && Mask.AllHold(laid.Carried, in at);
        var courses = Enumerable.Range(0, blocks.Count).TakeWhile(Fits).Count();
        if (courses == 0 || (laid.Whole && courses < blocks.Count)) return false;
        for (var course = 0; course < courses; course++)
            laying.Set(cover.Piece.Id, cell.X, first + step * course, cell.Z, blocks[course].Id, blocks[course].Data, cover.Part);
        return true;
    }
}
