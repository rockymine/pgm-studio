using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Record;
namespace PgmStudio.Build.Stamping;

/// <summary>The two cheap sky-marker shapes a goal can carry. Kept to a small enum rather than a single
/// fixed shape so a caller can key the shape to what kind of goal it is marking without inventing a new
/// stamper for it.</summary>
public enum GoalMarkerShape
{
    /// <summary>A solid <see cref="GoalMarkerStamper.Size"/>³ cube.</summary>
    Cube,

    /// <summary>A 3-D asterisk: one arm along each axis through the centre block, so it reads as a mark
    /// rather than a block even at a distance where a small cube would just look like a stray voxel.</summary>
    Cross,
}

/// <summary>
/// Stamps a small coloured marker high above a goal — a wool room, a destroyable, or a core — so a player
/// crossing open ground can tell where the goal is without a map. It floats <c>Clearance</c> blocks
/// above the map's authored build-height cap, never below it: a marker inside build range is a marker a
/// player could bury under a tower, and the whole point is that nobody can reach or grief it.
/// <para>Coordinates are absolute world blocks; every caller stamps one marker per already-fanned goal
/// entry (one wool room, one destroyable, one core, per symmetry-orbit image), which is what keeps a
/// mirrored board's markers matching without this stamper doing any orbit math of its own.</para>
/// </summary>
public static class GoalMarkerStamper
{
    /// <summary>Cube edge / cross arm span, in blocks.</summary>
    public const int Size = 3;

    /// <summary>The blocks a marker occupies, for a caller that has to scope a region to it. Both shapes
    /// fill the same <see cref="Size"/>³ box, so the box does not depend on which one is stamped — and a
    /// caller taking it from here rather than re-deriving it cannot scope a region the marker falls outside
    /// of (OB8).</summary>
    public static BlockCuboid Box(int centerX, int centerZ, int floorY)
    {
        const int half = Size / 2;
        return BlockCuboid.FromLast(centerX - half, floorY, centerZ - half,
                            centerX + half, floorY + Size - 1, centerZ + half);
    }

    /// <summary>Stamp the marker centred on (<paramref name="centerX"/>, <paramref name="centerZ"/>), its
    /// lowest block at <paramref name="floorY"/>, in <paramref name="woolDamage"/> wool. <paramref
    /// name="floorY"/> is the caller's to place — <c>BuildCeiling.MarkerOver</c> blocks over the
    /// build-height cap, clamped so the shape still fits under the world ceiling.</summary>
    public static void Stamp(
        VoxelWorld world, int centerX, int centerZ, int floorY, int woolDamage,
        GoalMarkerShape shape = GoalMarkerShape.Cube)
    {
        if (floorY < 0 || floorY + Size > VoxelWorld.MaxHeight) return;
        foreach (var (localX, localY, localZ) in Cells(shape))
            world.SetBlock(centerX + localX, floorY + localY, centerZ + localZ, Blocks.Wool, woolDamage);
    }

    /// <summary>The courses the marker <see cref="Stamp"/> writes hold in each of its columns, lowest and highest
    /// inclusive: what the build record keeps of it as a floating thing (<see cref="WorldProvenance.ClaimAloft"/>),
    /// so every read takes a marker the way it takes a cloud. Empty where <see cref="Stamp"/> writes nothing.</summary>
    public static Dictionary<(int X, int Z), (int Floor, int TopCourse)> Spans(
        int centerX, int centerZ, int floorY, GoalMarkerShape shape = GoalMarkerShape.Cube)
    {
        var spans = new Dictionary<(int X, int Z), (int Floor, int TopCourse)>();
        if (floorY < 0 || floorY + Size > VoxelWorld.MaxHeight) return spans;
        foreach (var (localX, localY, localZ) in Cells(shape))
        {
            var (cell, y) = ((centerX + localX, centerZ + localZ), floorY + localY);
            spans[cell] = spans.TryGetValue(cell, out var held) ? (Math.Min(held.Floor, y), Math.Max(held.TopCourse, y)) : (y, y);
        }
        return spans;
    }

    private static IEnumerable<(int X, int Y, int Z)> Cells(GoalMarkerShape shape)
    {
        const int half = Size / 2;
        if (shape == GoalMarkerShape.Cross)
        {
            for (var offset = -half; offset <= half; offset++)
            {
                yield return (offset, half, 0);
                yield return (0, half + offset, 0);
                yield return (0, half, offset);
            }
            yield break;
        }

        for (var localX = -half; localX <= half; localX++)
        for (var localY = -half; localY <= half; localY++)
        for (var localZ = -half; localZ <= half; localZ++)
            yield return (localX, half + localY, localZ);
    }
}
