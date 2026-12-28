using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Overlay;

/// <summary>Lays everything that covers the ground, which is snow.</summary>
public static class OverlayOperations
{
    /// <summary>Lays a cover on the site.</summary>
    public static void Lay(BuildSite site, GroundCover cover) => Lay(site.World, site.Log, cover, site.Around);

    /// <summary>Lays a cover.</summary>
    /// <param name="world">The world it is laid in.</param>
    /// <param name="log">The log its step is appended to.</param>
    /// <param name="cover">What is laid.</param>
    /// <param name="around">What its masks look at.</param>
    public static void Lay(VoxelWorld world, WorldProvenance log, GroundCover cover, MaskSurroundings around)
    {
        var laying = new Laying(world);
        around = around with { World = laying };
        foreach (var cell in cover.Cells) Cover(cover, around, laying, cell);
        laying.Lay(log, BuildOperations.Overlay);
    }

    private static void Cover(GroundCover cover, MaskSurroundings around, Laying laying, Column cell)
    {
        if (!cover.Ground.TryGetValue(cell, out var top) || top < 1) return;
        var writes = cover.Piece.Placement.Writes;
        var (into, landsOn) = (writes == Writes.Replace, Placer.Into(writes));
        var first = into ? top - 1 : StandingWater.In(laying, cell.X, top, cell.Z) is { Surface: var water } ? water + 1 : top;
        var position = new MaskPosition(cell, around.SampleOf(cell.X, cell.Z), top - 1, Around: around).At(first);
        if (!Mask.AllHold(cover.Masks, in position)) return;
        if (cover.Entries.FirstOrDefault(entry => Mask.AllHold(entry.Masks, in position)) is not { } laid) return;

        var blocks = laid.Material(position);
        var step = into ? -1 : 1;
        bool Fits(int course) => position.At(first + step * course) is var at
            && Placer.Lands(in at, landsOn);
        var courses = Enumerable.Range(0, blocks.Count).TakeWhile(Fits).Count();
        for (var course = 0; course < courses; course++)
            laying.Set(cover.Piece.Id, cell.X, first + step * course, cell.Z, blocks[course].Id, blocks[course].Data, cover.Part);
    }
}
