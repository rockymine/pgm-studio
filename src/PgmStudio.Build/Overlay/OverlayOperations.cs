using PgmStudio.Build.Reading;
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
        if (cover.Part == StampParts.Paving) site.Dressing.Stamps.Add(new StatedPiece(piece.Id, [.. Stated(cover, site.Around)]));
        var covered = Lay(site.World, site.Log, cover, site.Around);
        if (piece.Settings is PlacedProp) site.Dressing.Cover(piece, covered, cover.Part);
    }

    /// <summary>Lays a cover and answers the columns that took a block.</summary>
    /// <param name="world">The world it is laid in.</param>
    /// <param name="log">The log its step is appended to.</param>
    /// <param name="cover">What is laid.</param>
    /// <param name="around">What its masks look at.</param>
    public static IReadOnlyList<Column> Lay(VoxelWorld world, WorldProvenance log, GroundCover cover, MaskSurroundings around)
    {
        var laying = new Laying(world);
        around = around with { World = laying };
        List<Column> covered = [.. cover.Cells.Where(cell => Covers(cover, around, laying, cell))];
        laying.Lay(log, BuildOperations.Overlay);
        return covered;
    }

    private static IEnumerable<LaidBlock> Stated(GroundCover cover, MaskSurroundings around)
    {
        foreach (var cell in cover.Cells.Distinct())
        {
            if (!cover.Ground.TryGetValue(cell, out var top) || top < 1) continue;
            var position = new MaskPosition(cell, around.SampleOf(cell.X, cell.Z), top - 1, Around: around).At(top - 1);
            if (!Mask.AllHold(cover.Masks, in position)) continue;
            var block = cover.Entries[0].Material(position)[0];
            yield return new LaidBlock(cell.X, position.Y, cell.Z, block.Id, block.Data);
        }
    }

    private static bool Covers(GroundCover cover, MaskSurroundings around, Laying laying, Column cell)
    {
        if (!cover.Ground.TryGetValue(cell, out var top) || top < 1) return false;
        var writes = cover.Piece.Placement.Writes;
        var (into, landsOn) = (writes == Writes.Replace, Placer.Into(writes));
        var first = into ? top - 1 : StandingWater.In(laying, cell.X, top, cell.Z) is { Surface: var water } ? water + 1 : top;
        var position = new MaskPosition(cell, around.SampleOf(cell.X, cell.Z), top - 1, Around: around).At(first);
        if (!Mask.AllHold(cover.Masks, in position)) return false;
        if (cover.Entries.FirstOrDefault(entry => Mask.AllHold(entry.Masks, in position)) is not { } laid) return false;

        var blocks = laid.Material(position);
        var step = into ? -1 : 1;
        bool Fits(int course) => position.At(first + step * course) is var at
            && Placer.Lands(in at, landsOn) && Mask.AllHold(laid.Carried, in at);
        var courses = Enumerable.Range(0, blocks.Count).TakeWhile(Fits).Count();
        if (courses == 0 || (laid.Whole && courses < blocks.Count)) return false;
        for (var course = 0; course < courses; course++)
            laying.Set(cover.Piece.Id, cell.X, first + step * course, cell.Z, blocks[course].Id, blocks[course].Data, cover.Part);
        return true;
    }
}
