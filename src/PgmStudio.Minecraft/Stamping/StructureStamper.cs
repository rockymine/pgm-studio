using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Minecraft.Stamping;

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

    /// <summary>Lay a redstone-wire row on top of the surface between the two given block ends (inclusive),
    /// with a redstone torch replacing the wire at each end (ST1 — the conventional entrance-protection
    /// marker). The wire is stamped at full strength (its data value is the signal level, so 15 = a fully
    /// lit line). The two ends must share an axis (a straight row); the row is one block wide.</summary>
    public static void StampRedstoneLine(
        VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> surfaceTop,
        int x1, int z1, int x2, int z2)
    {
        var cells = RedstoneLineCells(x1, z1, x2, z2).ToList();
        for (var i = 0; i < cells.Count; i++)
        {
            var (x, z) = cells[i];
            var y = surfaceTop.GetValueOrDefault((x, z), 1);
            if (i == 0 || i == cells.Count - 1)
                world.SetBlock(x, y, z, Blocks.RedstoneTorch);
            else
                world.SetBlock(x, y, z, Blocks.RedstoneWire, 15);
        }
    }

    /// <summary>The columns <see cref="StampRedstoneLine"/> writes: the run itself, end to end. A caller
    /// recording what it covered walks this rather than the bounding rectangle of the two ends — the two are
    /// the same set only while the run is axis-aligned, which is what <c>EntranceRow</c> happens to produce
    /// and nothing states as a rule.</summary>
    public static IEnumerable<(int X, int Z)> RedstoneLineCells(int x1, int z1, int x2, int z2)
    {
        var dx = Math.Sign(x2 - x1);
        var dz = Math.Sign(z2 - z1);
        var steps = Math.Max(Math.Abs(x2 - x1), Math.Abs(z2 - z1));
        for (var i = 0; i <= steps; i++) yield return (x1 + dx * i, z1 + dz * i);
    }

    /// <summary>Place a <paramref name="size"/>³ iron-block cube over the given footprint min corner, resting
    /// on the surface its footprint spans (ST3). Every cube on a board comes through here, seated where
    /// <see cref="PgmStudio.Domain.RoomFrames.PlaceIron"/> resolved it (WX8). The base comes from the whole
    /// footprint (<see cref="PositionSnap.SurfaceYOver"/>) rather than one column, so an orbit image of the
    /// cube rests at the height its own image of the ground reached.</summary>
    public static void StampIronCubeAt(
        VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int minX, int minZ, int size)
    {
        var baseY = PositionSnap.SurfaceYOver(surfaceTop, minX, minZ, minX + size - 1, minZ + size - 1, 1);
        for (var lx = 0; lx < size; lx++)
        for (var lz = 0; lz < size; lz++)
        for (var ly = 0; ly < size; ly++)
            world.SetBlock(minX + lx, baseY + ly, minZ + lz, Blocks.IronBlock);
    }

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
        var (minX, minZ, maxX, maxZ) = ObjectiveFootprint.Centred(anchorX, anchorZ, PlatformSize, PlatformSize);
        var plateY = groundTop - 1 - PlatformDepth;
        return BlockCuboid.FromLast(minX, plateY, minZ, maxX, plateY, maxZ);
    }

    /// <summary>Bury the bedrock <paramref name="plate"/> (<see cref="Platform"/>) under a goal: the goal's
    /// foundation stands on ordinary terrain and this sits below it, so a tunnel dug up from beneath meets
    /// unbreakable rock before it reaches daylight and the ground the goal stands on cannot be mined out from
    /// under it. One course is deliberately the whole of the plate — a thicker slab reads as a wall grown out of
    /// the floor rather than a plate under it. No-ops where the plate lies below the world.
    ///
    /// <para><b>The ground is the caller's, and it is the goal's own.</b> The plate is a fixed
    /// <see cref="PlatformSize"/> square that the goal did not choose, so it routinely overhangs whatever the
    /// goal stands on — the lip of a platform, a stair beside it, the street over a sunken hall — and a plate
    /// resolving its own height over that footprint takes the highest column in it and buries itself under
    /// something else entirely. Reading the depth off the goal's own floor is what keeps the two from
    /// answering different questions about one place: there is one surface read per objective, and both the
    /// box and the plate are measured from it.</para>
    ///
    /// <para><b>A destroyable stands over one and a core does not</b> (the author's ruling). A destroyable is
    /// broken from above and nothing under it is play; a core is won by digging under it until the lava
    /// leaks, so the plate would be a floor the objective's own rules tell players to break through. Capping
    /// the dig at the plate's depth would make a core's <c>float</c>/<c>leak</c> pair asking for a deeper dig
    /// a pair the terrain silently refuses.</para></summary>
    public static void StampPlatform(VoxelWorld world, BlockCuboid plate)
    {
        if (plate.MinY < 0) return;
        for (var x = plate.MinX; x < plate.MaxX; x++)
        for (var z = plate.MinZ; z < plate.MaxZ; z++)
            world.SetBlock(x, plate.MinY, z, Blocks.Bedrock);
    }

    /// <summary>Set a goal's defence chest into the ground beside it. <b>The chest stands on the ground under
    /// the monument</b>, never on the plate: the plate is what goes into the terrain, the supply is what a
    /// defender walks up to, and one set into the plate is three courses down with whole ground over it — a
    /// cache nobody can see, reach, or guess at. So it takes <c>DefenseChest.Embed</c> at the centre column's
    /// own surface, with the course over it carved for the lid. It has no approach to front, the monument
    /// standing over it being reached from every side, so its facing is the default.
    ///
    /// <para>Separate from the plate because the two do not go together: every goal a team defends is worth
    /// supplying, and only a destroyable is worth flooring.</para></summary>
    public static void StampDefenseChest(
        VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> surfaceTop,
        int minX, int minZ, int maxX, int maxZ)
    {
        // The centre of the footprint, which is the goal's own anchor column on every footprint this is
        // called with. The chest rests on that column's own surface rather than on any level a plate was cut
        // at, so it stands on the ground beside the monument however the terrain runs under it.
        var groundTop = PositionSnap.SurfaceYOver(surfaceTop, minX, minZ, maxX, maxZ, 1);
        var (chestX, chestZ) = ((minX + maxX) / 2, (minZ + maxZ) / 2);
        DefenseChest.Embed(world, chestX, surfaceTop.GetValueOrDefault((chestX, chestZ), groundTop), chestZ,
                           BlockGeometry.Fronting(RoomEdge.PosZ));
    }

    /// <summary>Raise a solid bedrock wall in <paramref name="cells"/> from <paramref name="floor"/> — the bottom of
    /// the ground each column stands on, y 0 where it names none — to <see cref="RoomFrames.WallCourses"/>
    /// courses over the ground they cross (ST4) — the columns of a wall's line (<c>WallLine.Cells</c>). The top it
    /// reached is returned, so a caller can say how tall the wall came out.
    /// <para><b>The height comes from the ground as built, not from the surface the plan drew.</b> A
    /// piece states one surface and the modifiers then lift the ground under the seam by whatever they say, and a wall measured from the plan's own number does not move with it. <paramref name="topY"/>
    /// is the plan tier's answer and is used only where the surface has nothing to say about a column.</para>
    /// <para><b>The top is one level across the whole run, and that level is the highest ground the wall
    /// crosses.</b> A top that followed the ground per column would step with it and read as a curved wall; a top
    /// taken from the average buries the wall wherever the ground rises past it. The highest is the only level
    /// that is both straight and never under the terrain.</para></summary>
    public static int StampWall(
        VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> surfaceTop,
        IReadOnlyCollection<(int X, int Z)> cells, int topY, IReadOnlyDictionary<(int X, int Z), int>? floor = null)
    {
        var top = WallTop(surfaceTop, cells, topY);
        foreach (var (x, z) in cells)
            for (var y = floor?.GetValueOrDefault((x, z)) ?? 0; y <= top; y++) world.SetBlock(x, y, z, Blocks.Bedrock);
        return top;
    }

    /// <summary>The course an approach wall's bedrock tops out at: <see cref="RoomFrames.WallCourses"/> over
    /// the highest ground its columns cross, with <paramref name="topY"/> — the plan tier's own answer — as the
    /// fallback where the surface has nothing to say about them. The plan preview draws the wall from it too, so
    /// the preview and the stamp answer one height.</summary>
    public static int WallTop(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, IEnumerable<(int X, int Z)> cells, int topY)
    {
        var standing = int.MinValue;
        foreach (var cell in cells)
            if (surfaceTop.TryGetValue(cell, out var t) && t > standing) standing = t;
        if (standing == int.MinValue) standing = topY - RoomFrames.WallCourses + 1;
        return Math.Clamp(standing + RoomFrames.WallCourses - 1, 0, VoxelWorld.MaxHeight - 1);
    }

    /// <summary>How many courses of bedrock a wall stamped to <paramref name="top"/> stands proud of the
    /// lowest ground along its own run — the number ST4 caps, and the one a player at the low end meets.
    /// Answers <see cref="RoomFrames.WallCourses"/> on a seam whose ground is level.</summary>
    public static int WallCoursesProud(
        IReadOnlyDictionary<(int X, int Z), int> surfaceTop, IEnumerable<(int X, int Z)> cells, int top)
    {
        var lowest = int.MaxValue;
        foreach (var cell in cells)
            if (surfaceTop.TryGetValue(cell, out var t) && t < lowest) lowest = t;
        return lowest == int.MaxValue ? RoomFrames.WallCourses : top - lowest + 1;
    }
}
