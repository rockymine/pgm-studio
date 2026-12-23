using PgmStudio.World;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Dressing;
using PgmStudio.Intent;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Build.Stamping;

/// <summary>Lays the foundation a room stands on and the bedrock round an enclosure.</summary>
public static class StructureStamper
{
    /// <summary>Level the ground under a footprint, so what stands on it has no holes in its floor. This is
    /// the ground the building sits on, not the course a player walks on — that one is the shell's own floor
    /// part. Footprint is min-inclusive, max-exclusive (<c>[minX, maxX) × [minZ, maxZ)</c>).
    ///
    /// <para>The plinth is <b>level, at the footprint's own highest column</b>, because what stands on it is:
    /// a room takes one floor course over its whole frame, read from that same highest column, so a plinth
    /// following the ground column by column leaves the floor spanning air wherever the ground falls away
    /// under it. Levelling costs nothing where the ground is flat, which is the common case, and is the
    /// difference between a floor and a lid everywhere else.</para>
    ///
    /// <para>It fills in <b>stone</b>, which is what the terrain painter finishes (the painter rewrites
    /// only stone), so the ground a room stands on is painted like the ground around it rather than reading as
    /// a thing. That only holds while the painter is told the plinth is there: it reads a surface map,
    /// and a fill laid above the top that map states is a course the painter never addresses. The caller
    /// raises its map by <see cref="FoundationTops"/> before painting. A cell with no ground at all is left
    /// alone: there is nothing under it to level against, and building a column there would put a stack in
    /// open sky. Nothing is filled <b>downward</b>: what keeps a room from being entered from below is its own
    /// protection region, and a plinth sunk to <c>y 0</c> is a wall nobody drew.</para></summary>
    public static void StampFoundation(
        VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> surfaceTop,
        int minX, int minZ, int maxX, int maxZ, WorldProvenance record, PieceId piece)
    {
        var frame = new Frame(new ColumnRect(minX, minZ, maxX, maxZ).Centre);
        var floor = FoundationLevel(surfaceTop, FoundationCells(minX, minZ, maxX, maxZ)) - 1;
        Placer.Place(world, record, Foundation(surfaceTop, minX, minZ, maxX, maxZ, frame, floor),
            new Placement(frame, new Height.Absolute(floor)), piece);
    }

    /// <summary>The stone that raises every column to the footprint's highest ground, in <paramref name="frame"/> with y 0 at <paramref name="floor"/>.</summary>
    public static Stamp Foundation(IReadOnlyDictionary<(int X, int Z), int> surfaceTop,
        int minX, int minZ, int maxX, int maxZ, Frame frame, int floor) =>
        new([StampPart.Of(StampParts.Foundation, FoundationTops(surfaceTop, minX, minZ, maxX, maxZ)
            .SelectMany(top => Enumerable.Range(surfaceTop[top.Key], Math.Max(0, top.Value - surfaceTop[top.Key]))
                .Select(y => (Local: frame.ToLocal(top.Key), Y: y))).Select(block => (block.Local.X, block.Y - floor, block.Local.Z)), Blocks.Stone)]);


    /// <summary>The surface <see cref="StampFoundation"/> leaves behind: every footprint cell with ground under
    /// it, mapped to the levelled top the plinth raises it to. The level is read here and the fill walks it, so
    /// the courses written and the surface reported cannot disagree about where the plinth stops.
    ///
    /// <para>What a caller does with it is paint: a plinth is ground the build raised, and the painter finishes
    /// ground by reading a surface map, so a room's plinth stays raw stone until the map handed to the painter
    /// says the ground reaches the levelled top. A cell the plinth did not have to raise is in here too, at the
    /// top it already had — the footprint's own surface, whether or not it moved.</para></summary>
    public static Dictionary<(int X, int Z), int> FoundationTops(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int minX, int minZ, int maxX, int maxZ)
    {
        var level = FoundationLevel(surfaceTop, FoundationCells(minX, minZ, maxX, maxZ));
        var tops = new Dictionary<(int X, int Z), int>();
        foreach (var cell in FoundationCells(minX, minZ, maxX, maxZ))
            if (surfaceTop.ContainsKey(cell)) tops[cell] = level;             // no ground here to stand on
        return tops;
    }

    /// <summary>The course a foundation levels a footprint to: the highest topmost-air cell among
    /// <paramref name="cells"/>, and never below <c>y 1</c>. The one reading of a foundation's floor, for the
    /// stamp that lays it and for a check measuring what it lays.</summary>
    public static int FoundationLevel(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, IEnumerable<(int X, int Z)> cells)
    {
        var level = 1;
        foreach (var cell in cells) level = Math.Max(level, surfaceTop.GetValueOrDefault(cell, 1));
        return level;
    }

    /// <summary>The stamp families that lay a <see cref="StampFoundation"/>: the two rooms.</summary>
    public static readonly IReadOnlySet<string> FoundationKinds = new HashSet<string>(PieceKinds.Rooms, StringComparer.Ordinal);

    /// <summary>The columns <see cref="StampFoundation"/> fills, for a caller recording what it covered. Its
    /// footprint is <b>max-exclusive</b> and a provenance rect is max-inclusive, so the two disagree by a
    /// column on each axis wherever the bounds are carried across by hand rather than walked — which is what
    /// this exists to stop.</summary>
    public static IEnumerable<(int X, int Z)> FoundationCells(int minX, int minZ, int maxX, int maxZ)
    {
        for (var x = minX; x < maxX; x++)
        for (var z = minZ; z < maxZ; z++)
            yield return (x, z);
    }

    /// <summary>The bedrock of an enclosure's <paramref name="runs"/>, in <paramref name="frame"/> with y 0 at <paramref name="floor"/>.</summary>
    public static Stamp EnclosureRim(IEnumerable<ColumnSegment> runs, Frame frame, int floor) =>
        new([StampPart.Of("rim", runs.Select(run => (run, Local: frame.ToLocal(run.Cell))).SelectMany(at =>
            Enumerable.Range(Math.Max(at.run.YFloor, 0), Math.Max(0, Math.Min(at.run.YTop, VoxelWorld.MaxHeight) - Math.Max(at.run.YFloor, 0)))
                .Select(y => (at.Local.X, y - floor, at.Local.Z))), Blocks.Bedrock)]);
}
