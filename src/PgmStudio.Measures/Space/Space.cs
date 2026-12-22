using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What a measure reads: the build record, and where a measure needs them, the built blocks and the ground a player walks.</summary>
/// <param name="Record">Who laid each block.</param>
/// <param name="World">The built blocks, or null where no measure reads them.</param>
/// <param name="Ground">The ground a walk runs over, or null where no measure walks.</param>
/// <param name="Regions">The columns of each <see cref="PlayRegions"/> word, or null where none is read.</param>
public sealed record Space(WorldProvenance Record, VoxelWorld? World = null, WalkGround? Ground = null,
    IReadOnlyDictionary<string, Columns>? Regions = null)
{
    /// <summary>Where a player stands to reach the subject, or null where no ground stands near it.</summary>
    public WalkPlace? SeatOf(Subject subject) =>
        Ground is { } ground && Extent.Box(Record, subject) is { } box ? Walk.SeatBy(box, ground) : null;

    /// <summary>Which columns hold <paramref name="against"/>, and the piece there where it is no region.</summary>
    /// <param name="against">A region, stage, piece kind or part word.</param>
    /// <param name="seen">The courses asked, blind to anything over them or buried under them.</param>
    public Func<Column, (bool Holds, PieceId? Piece)> Holding(string against, CourseSet seen)
    {
        if (Array.IndexOf(PlayRegions.All, against) >= 0)
            return Regions?.GetValueOrDefault(against) is { } region ? column => (region.Contains(column), null) : _ => default;
        var before = Record.Before;
        var staged = Array.IndexOf(BuildStages.All, against) < 0 ? []
            : before.Steps.Where(step => step.Stage == against).Select(step => step.Piece).ToHashSet();
        var under = CourseSet.Span(0, seen.Highest);
        return column =>
        {
            var stack = before.StackAt(column.X, column.Z);
            foreach (var held in stack)
            {
                if (held.Piece.Kind != against && held.Part != against && !staged.Contains(held.Piece)) continue;
                if (held.Courses.Intersect(under) is not { IsEmpty: false } courses) continue;
                var over = CourseSet.Span(courses.Highest + 1, seen.Lowest);
                if (!stack.Any(cover => cover.Piece.OfTheGround && !cover.Courses.Intersect(over).IsEmpty)) return (true, held.Piece);
            }
            return default;
        };
    }
}
