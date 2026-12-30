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
    /// <summary>The lowest recorded block over course <paramref name="y"/> of a column, or null where none is.</summary>
    /// <param name="counted">The holdings that count as a roof, or null for all.</param>
    public static Roof? Roof(WorldProvenance record, int x, int y, int z, Func<ColumnPiece, bool>? counted = null)
    {
        var over = CourseSet.Span(y + 1, CourseSet.Height - 1);
        Roof? lowest = null;
        foreach (var held in record.StackAt(x, z))
            if (counted?.Invoke(held) != false && held.Courses.Intersect(over) is { IsEmpty: false } courses && !(lowest?.Course <= courses.Lowest))
                lowest = new(courses.Lowest, held);
        return lowest;
    }

    /// <summary>Whether a piece of <paramref name="kind"/> stands over some column of the subject.</summary>
    public static bool Roofs(WorldProvenance record, Subject subject, string kind) =>
        Extent.Box(record, subject) is { } box && subject.BlocksIn(record).Keys
            .Any(cell => Roof(record, cell.X, box.MinY, cell.Z, held => held.Piece.Kind == kind) is not null);

    /// <summary>Each column's courses of air up to the block over the subject's top, null where the sky is open.</summary>
    /// <param name="counted">The pieces that count as standing over it, or null for all.</param>
    public static IReadOnlyDictionary<Column, int?> Over(Space space, Subject subject, Func<PieceId, bool>? counted = null) =>
        subject.BlocksIn(space.Record).ToDictionary(own => own.Key, own =>
            Roof(space.Record, own.Key.X, own.Value.Highest, own.Key.Z, held => counted?.Invoke(held.Piece) != false)?.Course - own.Value.Highest - 1);

    /// <summary>The most blocks over a place a house's own roof may sit for the place to be inside it.</summary>
    public const int RoofReach = 12;

    /// <summary>The places each house floors and roofs.</summary>
    public static IReadOnlyDictionary<PieceId, List<WalkPlace>> Inside(WorldProvenance record, WalkGround ground) =>
        ground.Passable
            .Select(place => (Place: place, Floor: record.BlockAt(place.X, place.Y - 1, place.Z)))
            .Where(standing => standing.Floor is { } floor && StampParts.Within(floor.Part, StampParts.House)
                && Roof(record, standing.Place.X, standing.Place.Y + Player.Height - 1, standing.Place.Z, held => held.Piece == floor.Piece)?.Course
                    < standing.Place.Y + Player.Height + RoofReach)
            .GroupBy(standing => standing.Floor!.Value.Piece, standing => standing.Place).ToDictionary(house => house.Key, house => house.ToList());

    /// <summary>The faces of block x, y, z whose neighbour inside the world's height is a block <paramref name="matches"/> takes.</summary>
    public static IReadOnlyList<BlockStep> Faces(IBlockSource world, int x, int y, int z, Func<BlockRead, bool> matches) =>
    [
        .. BlockStep.Faces.Where(face => y + face.Y is >= 0 and < VoxelWorld.MaxHeight && face.From((x, y, z)) is var near && matches(BlockRead.Of(world, near.X, near.Y, near.Z))),
    ];

    /// <summary>The faces of block x, y, z a player can see: those whose neighbour does not stop sight.</summary>
    public static IReadOnlyList<BlockStep> Seen(IBlockSource world, int x, int y, int z) => Faces(world, x, y, z, beside => !beside.StopsSight);

    /// <summary>The courses over a cell up to the first block that ends them.</summary>
    /// <param name="passes">The blocks that end nothing, or null for air alone.</param>
    /// <param name="within">How many courses are looked at.</param>
    public static FreeCourses Above(IBlockSource world, int x, int y, int z, Func<BlockRead, bool>? passes = null, int within = VoxelWorld.MaxHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        return Free(world, x, y, z, new(0, 1, 0), passes, within);
    }

    /// <summary>The courses under a cell down to the first block that ends them.</summary>
    /// <param name="within">How many courses are looked at.</param>
    public static FreeCourses Below(IBlockSource world, int x, int y, int z, Func<BlockRead, bool>? passes = null, int within = VoxelWorld.MaxHeight) =>
        Free(world, x, y, z, new(0, -1, 0), passes, within);

    /// <summary>How many courses of air lie under <paramref name="blocks"/> before a column of theirs meets something, 0 where none does.</summary>
    public static int AirUnder(IBlockSource world, IReadOnlyList<BlockPlace> blocks) =>
        blocks.GroupBy(block => (block.X, block.Z))
            .Select(column => Below(world, column.Key.X, column.Min(block => block.Y), column.Key.Z))
            .Where(below => below.Until is not null).Select(below => below.Count).DefaultIfEmpty(0).Min();

    /// <summary>The lowest course of a column where a player stands with room for the whole body, or null.</summary>
    public static int? LowestStanding(IBlockSource world, int x, int z)
    {
        for (var y = 0; y + Player.Height < VoxelWorld.MaxHeight; y++)
            if (BlockRead.Of(world, x, y, z) is { IsAir: false } floor && !floor.Is(BlockTag.Liquid | BlockTag.OnGround)
                && Above(world, x, y, z, over => !over.InTheWay, Player.Height).Count == Player.Height) return y + 1;
        return null;
    }

    /// <summary>The columns of a subject that have no ground under them.</summary>
    /// <param name="surface">Each column of ground.</param>
    public static IReadOnlyList<Column> Unfounded(WorldProvenance record, Subject subject, IReadOnlyDictionary<Column, int> surface) =>
        [.. subject.BlocksIn(record).Keys.Where(cell => !StillGround(record, cell, surface, subject.OnePiece())).Order()];

    /// <summary>Whether a column has ground and no other piece has taken its highest block away.</summary>
    /// <param name="own">The piece asked, whose own blocks are no ground, or null.</param>
    public static bool StillGround(WorldProvenance record, Column column, IReadOnlyDictionary<Column, int> surface, PieceId? own = null)
    {
        if (!surface.TryGetValue(column, out var top)) return false;
        if (!record.StackAt(column.X, column.Z).Any()) return true;
        bool Has(IReadOnlyList<StepPart> parts) => parts.Any(part => part.Columns.TryGetValue(column, out var courses) && courses.Contains(top - 1));
        return (record.BlockAt(column.X, top - 1, column.Z) is { } held && held.Piece != own)
            || !(record.Steps.LastOrDefault(step => step.Piece != own && (Has(step.Laid) || Has(step.Removed))) is { } last && !Has(last.Laid));
    }

    /// <summary>The free blocks from a cell on along a step, itself left out.</summary>
    /// <param name="free">The blocks that count as free, or null for air alone.</param>
    /// <param name="most">How many blocks are looked at.</param>
    public static FreeCourses Free(IBlockSource world, int x, int y, int z, BlockStep step, Func<BlockRead, bool>? free = null, int most = VoxelWorld.MaxHeight)
    {
        var count = 0;
        for (var at = step.From((x, y, z)); count < most && at.Y is >= 0 and < VoxelWorld.MaxHeight; at = step.From(at), count++)
            if (BlockRead.Of(world, at.X, at.Y, at.Z) is var block && !(free?.Invoke(block) ?? block.IsAir)) return new(count, block);
        return new(count, null);
    }
}
