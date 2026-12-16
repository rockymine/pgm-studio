using PgmStudio.World;
using PgmStudio.Build.Dressing;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Build.Stamping;

/// <summary>
/// Stamps the plan-derived layout structures onto a synthesised world (docs/generator/rules-history.md
/// ST1–ST4): a wool-room bedrock floor column, a wool-room entrance redstone line with end torches, a
/// 4×4×4 iron cube resting on the surface, and a pre-built bedrock approach wall. Every method takes the
/// per-column surface top (the first air Y above the solid terrain, where structures rest) so the stamps
/// sit on the real terrain rather than a fixed level. Coordinates are absolute world block coordinates —
/// the caller has already resolved and fanned them across the symmetry orbit.
/// </summary>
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
        int minX, int minZ, int maxX, int maxZ)
    {
        foreach (var (cell, level) in FoundationTops(surfaceTop, minX, minZ, maxX, maxZ))
            for (var y = surfaceTop[cell]; y < level; y++) world.SetBlock(cell.X, y, cell.Z, Blocks.Stone);
    }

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

    /// <summary>The stamps that lay a <see cref="StampFoundation"/>, by the <c>Kind</c> their
    /// <c>StampId</c> carries — the two room frames, and nothing else.
    ///
    /// <para>It sits here rather than with the rule that reads it because this is the file that lays the
    /// thing: a kind added to the two call sites is a kind added a few lines from this set. What it exists
    /// for is that a foundation levels a whole footprint at its own highest, and a reader measuring a
    /// structure against the ground beside it is only entitled to that maximum where something actually
    /// levelled. A bedrock approach wall is bedrock from <c>y 0</c> by construction, a redstone line is
    /// wire laid on the surface, and a goal's plate is buried under the ground it already stood on — none
    /// of the three levels anything, and against a footprint that spans a step the maximum belongs to no
    /// cell the neighbour touches.</para></summary>
    public static readonly IReadOnlySet<string> FoundationKinds =
        new HashSet<string>(StringComparer.Ordinal) { "wool", "spawn" };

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

    /// <summary>An entrance line: full-strength redstone wire on the surface between two blocks, a torch at each end (ST1).</summary>
    public static Stamp RedstoneLine(
        StampId? owner, IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int x1, int z1, int x2, int z2)
    {
        var cells = Cells.Line((x1, z1), (x2, z2)).ToList();
        var blocks = cells.Select((cell, at) => new LaidBlock(cell.X, surfaceTop.GetValueOrDefault(cell, 1), cell.Z,
            at == 0 || at == cells.Count - 1 ? Blocks.RedstoneTorch : Blocks.RedstoneWire,
            at == 0 || at == cells.Count - 1 ? 0 : 15));
        return new Stamp(owner, ProvenancePass.Structure, [new StampPart(LinePart, [.. blocks])]);
    }

    /// <summary>The part name of an entrance line.</summary>
    public const string LinePart = "line";

    /// <summary>A <paramref name="size"/>³ cube of <paramref name="block"/> over the min corner, resting on the highest
    /// surface its footprint spans (ST3, WX8).</summary>
    public static Stamp IronCube(
        StampId? owner, IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int minX, int minZ, int size,
        int block = Blocks.IronBlock)
    {
        var footprint = new ColumnRect(minX, minZ, minX + size, minZ + size);
        var baseY = PositionSnap.SurfaceYOver(surfaceTop, Columns.Of(footprint), 1);
        return new Stamp(owner, ProvenancePass.Structure,
            [StampPart.Of(CubePart, footprint.Box(baseY, baseY + size - 1).Blocks(), block)]);
    }

    /// <summary>The part name of a resource cube.</summary>
    public const string CubePart = "cube";

    /// <summary>The platform's XZ span in blocks — a fixed 5×5, independent of the destroyable's own
    /// footprint, because its job is stopping a shaft dug up from below rather than matching what stands
    /// on it.</summary>
    public const int PlatformSize = 5;

    /// <summary>How many courses of ordinary terrain a goal's plate is buried under, counted from the
    /// ground's own top block (the author's number). One is enough to stop an undermine and leaves nothing
    /// between the surface and the rock; three opens a two-course space under the goal, which is where its
    /// defence chest stands.</summary>
    public const int PlatformDepth = 3;

    /// <summary>The plate under a goal anchored on column <paramref name="anchorX"/>, <paramref name="anchorZ"/>:
    /// the <see cref="PlatformSize"/> square centred on it, one course thick, <see cref="PlatformDepth"/> courses
    /// beneath the top block of the ground the goal stands on, whose first course of air is
    /// <paramref name="groundTop"/>. Its <c>MinY</c> is below 0 where that ground is too shallow to bury it under.
    /// The stamper lays this box and the world check reads it back.</summary>
    public static BlockCuboid Platform(int anchorX, int anchorZ, int groundTop)
    {
        var plateY = groundTop - 1 - PlatformDepth;
        return ObjectiveFootprint.Centred(anchorX, anchorZ, PlatformSize, PlatformSize).Box(plateY, plateY);
    }

    /// <summary>The bedrock <paramref name="plate"/> buried under a destroyable; empty where it lies below the world.</summary>
    public static Stamp PlatformStamp(StampId? owner, BlockCuboid plate) =>
        new(owner, ProvenancePass.Structure,
            plate.MinY < 0 ? [] : [StampPart.Of(PlatePart, plate.Blocks(), Blocks.Bedrock)]);

    /// <summary>The part name of a goal's plate.</summary>
    public const string PlatePart = "plate";

    /// <summary>A goal's defence chest, set into the surface of the centre column of <paramref name="footprint"/>.</summary>
    public static Stamp GoalChest(StampId? owner, IReadOnlyDictionary<(int X, int Z), int> surfaceTop, ColumnRect footprint)
    {
        var groundTop = PositionSnap.SurfaceYOver(surfaceTop, Columns.Of(footprint), 1);
        var (chestX, chestZ) = ((footprint.MinX + footprint.LastX) / 2, (footprint.MinZ + footprint.LastZ) / 2);
        return DefenseChest.Embed(owner, chestX, surfaceTop.GetValueOrDefault((chestX, chestZ), groundTop), chestZ,
                                  BlockGeometry.Fronting(Side.South));
    }

    /// <summary>A defense wall: bedrock in every one of <paramref name="cells"/> from its <paramref name="floor"/> (y 0 by default) up to <paramref name="top"/> (ST4).</summary>
    public static Stamp Wall(
        StampId? owner, IReadOnlyCollection<(int X, int Z)> cells, int top, IReadOnlyDictionary<(int X, int Z), int>? floor = null) =>
        new(owner, ProvenancePass.Structure, [StampPart.Of(WallPart,
            cells.SelectMany(cell => Enumerable.Range(floor?.GetValueOrDefault(cell) ?? 0, Math.Max(0, top + 1 - (floor?.GetValueOrDefault(cell) ?? 0)))
                                          .Select(y => (cell.X, y, cell.Z))), Blocks.Bedrock)]);

    /// <summary>The part name of a defense wall.</summary>
    public const string WallPart = "wall";

    /// <summary>The course an approach wall's bedrock tops out at: <see cref="RoomFrames.WallCourses"/> over
    /// the highest ground its columns cross, with <paramref name="topY"/> — the plan tier's own answer — as the
    /// fallback where the surface has nothing to say about them. The plan preview draws the wall from it too, so
    /// the preview and the stamp answer one height.</summary>
    public static int WallTop(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, IEnumerable<(int X, int Z)> cells, int topY)
    {
        var standing = PositionSnap.SurfaceYOver(surfaceTop, cells.Select(cell => (Column)cell), topY - RoomFrames.WallCourses + 1);
        return Math.Clamp(standing + RoomFrames.WallCourses - 1, 0, VoxelWorld.MaxHeight - 1);
    }

    /// <summary>How many courses of bedrock a wall stamped to <paramref name="top"/> stands proud of the
    /// lowest ground along its own run — the number ST4 caps, and the one a player at the low end meets.
    /// Answers <see cref="RoomFrames.WallCourses"/> on a seam whose ground is level.</summary>
    public static int WallCoursesProud(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, IEnumerable<(int X, int Z)> cells, int top)
    {
        var lowest = PositionSnap.SurfaceYUnder(surfaceTop, cells.Select(cell => (Column)cell), int.MaxValue);
        return lowest == int.MaxValue ? RoomFrames.WallCourses : top - lowest + 1;
    }
}
