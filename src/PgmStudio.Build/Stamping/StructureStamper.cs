using PgmStudio.World;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Dressing;
using PgmStudio.Intent;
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

    /// <summary>An entrance line between two columns of its own frame: full-strength redstone wire, a torch at each end (ST1).</summary>
    public static Stamp RedstoneLine(Column from, Column to)
    {
        var cells = Shape.Line([from, to], 0.5).Cells().ToList();
        var blocks = cells.Select((cell, at) => new LaidBlock(cell.X, 0, cell.Z,
            at == 0 || at == cells.Count - 1 ? Blocks.RedstoneTorch : Blocks.RedstoneWire,
            at == 0 || at == cells.Count - 1 ? 0 : 15));
        return new Stamp([new StampPart(StampParts.Line, [.. blocks])]);
    }


    /// <summary>A <paramref name="size"/>³ cube of <paramref name="block"/> centred on its frame's origin (ST3, WX8).</summary>
    public static Stamp IronCube(int size, int block = Blocks.IronBlock)
    {
        return new Stamp([StampPart.Of(StampParts.Cube, ObjectiveFootprint.Centred(0, 0, size, size).Box(0, size - 1).Blocks(), block)]);
    }


    /// <summary>The longest passage cut from the box out to the face of its wall, the row of cobweb included.</summary>
    public const int MaxScoreBoxPassage = 4;

    /// <summary>The recipe of a score box: local x along its door, z out of it, y from its floor up.</summary>
    /// <param name="size">The box, its width along the door.</param>
    /// <param name="passage">How many open rows lie before it, the first holding the cobweb.</param>
    /// <param name="color">The clay damage of its floor.</param>
    /// <param name="stands">Whether a block stands at a position already.</param>
    public static Stamp ScoreBox(BlockSize size, int passage, int color, Func<(int X, int Y, int Z), bool> stands)
    {
        var recess = new ColumnRect(0, -size.Depth, size.Width, passage);
        var hollow = recess.Box(0, size.Height - 1);
        var shell = new ColumnRect(-1, -size.Depth - 1, size.Width + 1, passage).Box(-1, size.Height);
        var floor = recess.Box(-1, -1);
        return new Stamp([
            StampPart.Of(StampParts.Wall, shell.Blocks().Where(at => !hollow.Contains(at.X, at.Y, at.Z) && !floor.Contains(at.X, at.Y, at.Z) && !stands(at)),
                Blocks.Bedrock),
            StampPart.Of(StampParts.Floor, floor.Blocks(), Blocks.StainedClay, color),
            StampPart.Of(StampParts.Air, hollow.Blocks().Where(at => !IsScoreBoxDoor(at)), Blocks.Air),
            StampPart.Of(StampParts.Door, hollow.Blocks().Where(IsScoreBoxDoor), Blocks.Cobweb),
        ]);
    }

    /// <summary>The rows from a box out to the first open one, at least the one its cobweb stands in.</summary>
    /// <param name="size">The box, its width along the door.</param>
    /// <param name="stands">Whether a block stands at a position of the recipe.</param>
    public static int ScoreBoxPassage(BlockSize size, Func<(int X, int Y, int Z), bool> stands) =>
        Math.Max(1, Enumerable.Range(0, MaxScoreBoxPassage + 1)
            .FirstOrDefault(row => new ColumnRect(0, row, size.Width, row + 1).Box(0, size.Height - 1).Blocks().All(at => !stands(at))));

    private static bool IsScoreBoxDoor((int X, int Y, int Z) at) => at is { Y: 0, Z: 0 };

    /// <summary>The platform's XZ span in blocks — a fixed 5×5, independent of the destroyable's own
    /// footprint, because its job is stopping a shaft dug up from below rather than matching what stands
    /// on it.</summary>
    public const int PlatformSize = 5;

    /// <summary>How many courses of ordinary terrain a goal's plate is buried under, counted from the
    /// ground's own top block (the author's number). One is enough to stop an undermine and leaves nothing
    /// between the surface and the rock; three opens a two-course space under the goal, which is where its
    /// defence chest stands.</summary>
    public const int PlatformDepth = 3;

    /// <summary>The plate buried under a goal: one course, centred on a column, below the ground top the goal stands on.</summary>
    /// <param name="centreX">The x of the column.</param>
    /// <param name="centreZ">The z of the column.</param>
    /// <param name="groundTop">The first course of air over the ground.</param>
    public static BlockCuboid Platform(int centreX, int centreZ, int groundTop)
    {
        var plateY = groundTop - 1 - PlatformDepth;
        return ObjectiveFootprint.Centred(centreX, centreZ, PlatformSize, PlatformSize).Box(plateY, plateY);
    }

    /// <summary>The bedrock plate buried under a goal, <see cref="PlatformSize"/> square and one course, centred on its frame's origin.</summary>
    public static Stamp PlatformStamp()
    {
        return new Stamp([StampPart.Of(StampParts.Plate,
            ObjectiveFootprint.Centred(0, 0, PlatformSize, PlatformSize).Box(0, 0).Blocks(), Blocks.Bedrock)]);
    }


    /// <summary>A defense wall: bedrock in each column of its own frame from that column's floor course up to <paramref name="top"/> (ST4).</summary>
    public static Stamp Wall(IEnumerable<(Column At, int Floor)> columns, int top) =>
        new([StampPart.Of(StampParts.Wall, columns.SelectMany(column =>
            Enumerable.Range(column.Floor, Math.Max(0, top + 1 - column.Floor)).Select(y => (column.At.X, y, column.At.Z))), Blocks.Bedrock)]);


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
