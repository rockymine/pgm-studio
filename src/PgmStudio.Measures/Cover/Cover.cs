using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What stands over, under and beside the blocks of a subject.</summary>
public static class Cover
{
    /// <summary>Whether a piece of <paramref name="kind"/> stands over some column of the subject.</summary>
    public static bool Roofs(WorldProvenance record, Subject subject, string kind) =>
        Extent.Box(record, subject) is { } box && subject.BlocksIn(record).Keys.Any(cell => record.StackAt(cell.X, cell.Z)
            .Any(held => held.Piece.Kind == kind && held.Courses.Highest > box.MinY));

    /// <summary>Each column's courses of air up to the block over the subject's top, null where the sky is open.</summary>
    /// <param name="space">What may be read.</param>
    /// <param name="subject">The one piece measured.</param>
    /// <param name="counted">The pieces that count as standing over it, or null for all.</param>
    public static IReadOnlyDictionary<(int X, int Z), int?> Over(Space space, Subject subject, Func<PieceId, bool>? counted = null)
    {
        var own = subject.BlocksIn(space.Record);
        var over = new Dictionary<(int X, int Z), int?>();
        foreach (var (cell, courses) in own)
        {
            var others = space.Record.StackAt(cell.X, cell.Z).Where(held => counted?.Invoke(held.Piece) != false)
                .Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses));
            var above = others.Except(courses).Intersect(CourseSet.Span(courses.Highest + 1, CourseSet.Height - 1));
            over[cell] = above.IsEmpty ? null : above.Lowest - courses.Highest - 1;
        }
        return over;
    }

    /// <summary>The most blocks over a place a house's own roof may sit for the place to be inside it.</summary>
    public const int RoofReach = 12;

    /// <summary>The places each house floors and roofs.</summary>
    public static IReadOnlyDictionary<PieceId, List<WalkPlace>> Inside(WorldProvenance record, WalkGround ground) =>
        ground.Passable
            .Select(place => (Place: place, Floor: record.BlockAt(place.X, place.Y - 1, place.Z)))
            .Where(standing => standing.Floor is { } floor && StampParts.Within(floor.Part, StampParts.House)
                && Enumerable.Range(standing.Place.Y + Walk.Headroom, RoofReach)
                    .Any(y => record.BlockAt(standing.Place.X, y, standing.Place.Z)?.Piece == floor.Piece))
            .GroupBy(standing => standing.Floor!.Value.Piece, standing => standing.Place).ToDictionary(house => house.Key, house => house.ToList());

    /// <summary>The faces of block x, y, z whose neighbour inside the world's height is a block <paramref name="matches"/> takes.</summary>
    public static IReadOnlyList<BlockStep> Faces(IBlockSource world, int x, int y, int z, Func<BlockRead, bool> matches) =>
    [
        .. BlockStep.Faces.Where(face => y + face.Y is >= 0 and < VoxelWorld.MaxHeight && matches(BlockRead.Of(world, x + face.X, y + face.Y, z + face.Z))),
    ];

    /// <summary>The faces of block x, y, z a player can see: those whose neighbour does not stop sight.</summary>
    public static IReadOnlyList<BlockStep> Seen(IBlockSource world, int x, int y, int z) => Faces(world, x, y, z, beside => !beside.StopsSight);

    /// <summary>The block that lies directly over x, y, z.</summary>
    public static BlockRead BlockOver(IBlockSource world, int x, int y, int z) => BlockRead.Of(world, x, y + 1, z);

    /// <summary>The block that lies directly under x, y, z.</summary>
    public static BlockRead BlockUnder(IBlockSource world, int x, int y, int z) => BlockRead.Of(world, x, y - 1, z);

    /// <summary>The free courses over a cell; from course -1, those from the bottom up.</summary>
    /// <param name="free">The blocks that count as free, or null for air alone.</param>
    public static FreeCourses FreeOver(IBlockSource world, int x, int y, int z, Func<BlockRead, bool>? free = null) =>
        Free(world, x, y, z, 1, free);

    /// <summary>The free courses under a cell.</summary>
    /// <param name="free">The blocks that count as free, or null for air alone.</param>
    public static FreeCourses FreeUnder(IBlockSource world, int x, int y, int z, Func<BlockRead, bool>? free = null) =>
        Free(world, x, y, z, -1, free);

    private static FreeCourses Free(IBlockSource world, int x, int y, int z, int step, Func<BlockRead, bool>? free)
    {
        var count = 0;
        for (var course = y + step; course is >= 0 and < VoxelWorld.MaxHeight; course += step, count++)
            if (BlockRead.Of(world, x, course, z) is var block && !(free?.Invoke(block) ?? block.IsAir)) return new(count, block);
        return new(count, null);
    }
}
