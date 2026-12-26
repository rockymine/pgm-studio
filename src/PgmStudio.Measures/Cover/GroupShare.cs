using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The blocks a subject laid, stands on or stands against, which a group of the catalogue is counted among.</summary>
public static class GroupShare
{
    /// <summary>The top ground block of each column of a region, or every block a piece laid.</summary>
    public static IReadOnlyList<BlockRead>? Laid(Space space, Subject subject)
    {
        if (space.World is not { } world) return null;
        if (subject.Kind != SubjectKind.Region)
            return [.. subject.BlocksIn(space.Record).SelectMany(own => own.Value.Courses().Select(y => BlockRead.Of(world, own.Key.X, y, own.Key.Z)))];
        return space.Surface is not { } surface || space.Regions?.GetValueOrDefault(subject.Word!) is not { } region ? null
            : [.. region.Where(column => surface.GetValueOrDefault(column) > 0).Select(column => BlockRead.Of(world, column.X, surface[column] - 1, column.Z))];
    }

    /// <summary>The block under the lowest block of each column of a piece.</summary>
    public static IReadOnlyList<BlockRead>? Under(Space space, Subject subject) => space.World is not { } world ? null
        : [.. subject.BlocksIn(space.Record).Where(own => own.Value.Lowest > 0).Select(own => Cover.Below(world, own.Key.X, own.Value.Lowest, own.Key.Z, _ => false).Until).OfType<BlockRead>()];

    /// <summary>The ground in the ring of columns round a piece's foot, at the blocks that stand against it.</summary>
    /// <param name="space">What is read.</param>
    /// <param name="subject">The piece, or the part of it that stands on the ground.</param>
    /// <param name="bare">Whether snow is looked through.</param>
    public static IReadOnlyList<BlockRead>? Beside(Space space, Subject subject, bool bare)
    {
        if (space.World is not { } world) return null;
        var own = subject.BlocksIn(space.Record);
        return Beside(world, space.Record, own.Where(column => Rests(column.Key, column.Value.Lowest)).ToDictionary(column => column.Key, column => column.Value), bare, subject.Piece);

        bool Rests(Column cell, int lowest) => lowest > 0 && Cover.Below(world, cell.X, lowest, cell.Z, within: 1).Until is { } under && !under.Is(BlockTag.OnGround);
    }

    /// <summary>The ground in the ring round the columns a foot takes.</summary>
    /// <param name="world">The built blocks.</param>
    /// <param name="record">Who laid them.</param>
    /// <param name="foot">The courses it takes in each column.</param>
    /// <param name="bare">Whether snow is looked through.</param>
    /// <param name="own">The piece itself, or null.</param>
    public static IReadOnlyList<BlockRead> Beside(VoxelWorld world, WorldProvenance record, IReadOnlyDictionary<Column, CourseSet> foot, bool bare, PieceId? own = null)
    {
        var ring = new List<BlockRead>();
        foreach (var cell in Columns.Of(foot.Keys).Grown(1, Neighbours.Eight))
        {
            if (foot.ContainsKey(cell)) continue;
            var against = cell.Beside(Neighbours.Eight).Select(beside => foot.GetValueOrDefault(beside))
                .Where(courses => !courses.IsEmpty).ToList();
            var lowest = against.Min(courses => courses.Lowest);
            var highest = Math.Max(against.Max(courses => courses.Highest), lowest + Step.OneBlockClimb);
            var y = lowest;
            while (y <= highest && Stands(cell, y)) y++;
            while (y > 0 && y >= lowest - Step.OneBlockClimb && !Stands(cell, y - 1)) y--;
            if (y == 0 || y > highest || y < lowest - Step.OneBlockClimb) continue;
            var ground = BlockRead.Of(world, cell.X, y - 1, cell.Z);
            if (!ground.Is(BlockTag.Liquid) && record.BlockAt(cell.X, y - 1, cell.Z)?.Piece.Built != true) ring.Add(ground);
        }
        return ring;

        bool Stands(Column cell, int y) => BlockRead.Of(world, cell.X, y, cell.Z) is { IsAir: false } block
            && !block.Is(BlockTag.OnGround) && !(bare && block.Is(Snow)) && (own is null || record.BlockAt(cell.X, y, cell.Z) is not { } held || record.WholePieceOf(held.Piece) != own);
    }

    /// <summary>A ring with blocks of a group, without the rim of the land where that is of another.</summary>
    public static IReadOnlyList<BlockRead> InsideTheRim(IReadOnlyList<BlockRead> ring, Func<BlockRead, bool> holds, IReadOnlyDictionary<Column, int>? surface)
    {
        return surface is not null && ring.Any(holds) ? [.. ring.Where(block => holds(block) || !Rim(block))] : ring;

        bool Rim(BlockRead block) => new Column(block.At.X, block.At.Z).Beside().Any(beside => surface.GetValueOrDefault(beside) == 0);
    }

    /// <summary>The share two sets of blocks have in tones alike, from 0 to 1, or null without a tone.</summary>
    public static double? ToneShare(IReadOnlyList<BlockRead> first, IReadOnlyList<BlockRead> second)
    {
        var (one, other) = (Tones(first), Tones(second));
        return one.Count == 0 || other.Count == 0 ? null : one.Sum(tone => Math.Min(tone.Value, other.GetValueOrDefault(tone.Key)));
    }

    /// <summary>The share of each look among the blocks that have a tone.</summary>
    public static IReadOnlyDictionary<string, double> Tones(IReadOnlyList<BlockRead> blocks)
    {
        var named = blocks.Select(block => BlockGroups.LooksLike(block.Id, block.Data)).OfType<string>().ToList();
        return named.GroupBy(tone => tone).ToDictionary(tone => tone.Key, tone => (double)tone.Count() / named.Count);
    }

    private static readonly BlockGroup Snow = BlockGroups.Named(BlockGroups.Snow)!;
}
