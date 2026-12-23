using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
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

    /// <summary>The block a piece stands on in the column it was placed at, plants passed over, or null.</summary>
    public static (int Id, int Data, (int X, int Y, int Z) At)? Under(Space space, PieceId thing)
    {
        if (space.World is not { } world || space.Record.Listed(thing) is not { } piece) return null;
        var (x, z) = piece.Placement.Frame.Origin;
        if (!space.Record.BlocksOf(thing).TryGetValue((x, z), out var own)) return null;
        var before = space.Record.Before;
        var y = own.Lowest;
        while (y < CourseSet.Height && Stands(y)) y++;
        while (y >= 0 && !Stands(y)) y--;
        if (y < 0) return null;
        var (id, data) = world.GetBlock(x, y, z);
        return (id, data, (x, y, z));

        bool Stands(int course) => world.GetBlock(x, course, z).Id != Blocks.Air
            && before.BlockAt(x, course, z)?.Piece is var held && held != thing && held?.Kind != PieceKinds.Flora;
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
    public static IReadOnlyList<(int X, int Y, int Z)> Faces(VoxelWorld world, int x, int y, int z, Func<int, bool> matches) =>
    [
        .. Sides.Where(face => y + face.Y >= 0 && y + face.Y < VoxelWorld.MaxHeight
                               && matches(world.GetBlock(x + face.X, y + face.Y, z + face.Z).Id)),
    ];

    private static readonly (int X, int Y, int Z)[] Sides = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
}
