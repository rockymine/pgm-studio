using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>What a step did to a block another piece had laid.</summary>
public enum Taken
{
    /// <summary>It laid a block of its own there.</summary>
    Replaced,

    /// <summary>It turned the block to air.</summary>
    Removed,

    /// <summary>It gave the block another material.</summary>
    Coloured,
}

/// <summary>The courses of one column that a piece laid and a step of another piece took.</summary>
/// <param name="Piece">The piece that laid them.</param>
/// <param name="Part">The part they were laid as, or null.</param>
/// <param name="By">The step that took them.</param>
/// <param name="How">What the step did to them.</param>
/// <param name="Cell">The column.</param>
/// <param name="Courses">The courses taken.</param>
public sealed record Loss(PieceId Piece, string? Part, BuildStep By, Taken How, (int X, int Z) Cell, CourseSet Courses)
{
    /// <summary>The blocks taken, lowest first.</summary>
    public IEnumerable<(int X, int Y, int Z)> Blocks => Courses.Courses().Select(course => (Cell.X, course, Cell.Z));
}

/// <summary>The blocks that pieces laid and lost to other pieces.</summary>
public static class Losses
{
    private sealed class Stack
    {
        public readonly List<(PieceId Piece, string? Part, CourseSet Courses)> Held = [];
        public readonly List<Loss> Lost = [];
    }

    /// <summary>Every loss of the record, each block under the last step that took it, in no set order.</summary>
    /// <param name="record">The build record.</param>
    /// <param name="only">The pieces whose losses are read, or null for all.</param>
    public static IReadOnlyList<Loss> Of(WorldProvenance record, IReadOnlySet<PieceId>? only = null)
    {
        var stacks = new Dictionary<(int X, int Z), Stack>();
        void TakeAt((int X, int Z) cell, BuildStep step, Taken how, CourseSet courses)
        {
            if (stacks.TryGetValue(cell, out var stack)) Take(stack, step, how, cell, courses);
        }
        foreach (var step in record.Steps)
        {
            foreach (var (cell, courses) in step.Removed.SelectMany(part => part.Columns)) TakeAt(cell, step, Taken.Removed, courses);
            foreach (var (part, columns) in step.Laid)
                foreach (var (cell, courses) in columns)
                {
                    if (courses.IsEmpty) continue;
                    TakeAt(cell, step, Taken.Replaced, courses);
                    if (only?.Contains(step.Piece) == false) continue;
                    if (!stacks.TryGetValue(cell, out var stack)) stacks[cell] = stack = new Stack();
                    Without(stack.Lost, loss => loss.Piece == step.Piece, courses);
                    stack.Held.Add((step.Piece, part, courses));
                }
            foreach (var (_, columns) in step.Coloured)
                foreach (var (cell, courses) in columns) TakeAt(cell, step, Taken.Coloured, courses);
        }
        return [.. stacks.Values.SelectMany(stack => stack.Lost)];
    }

    /// <summary>The share of the blocks <paramref name="subject"/> laid that <paramref name="lost"/> takes, colours aside.</summary>
    public static double Share(WorldProvenance record, Subject subject, IEnumerable<Loss> lost)
    {
        var gone = lost.Where(loss => loss.How != Taken.Coloured).Sum(loss => loss.Courses.Count);
        return gone == 0 ? 0 : (double)gone / (gone + subject.BlocksIn(record).Values.Sum(courses => courses.Count));
    }

    private static void Take(Stack stack, BuildStep step, Taken how, (int X, int Z) cell, CourseSet courses)
    {
        for (var index = stack.Held.Count - 1; index >= 0; index--)
        {
            var (piece, part, held) = stack.Held[index];
            var taken = held.Intersect(courses);
            if (taken.IsEmpty) continue;
            Without(stack.Lost, loss => loss.Piece == piece, taken);
            if (piece != step.Piece) stack.Lost.Add(new Loss(piece, part, step, how, cell, taken));
            if (how == Taken.Coloured) continue;
            if (held.Except(taken) is { IsEmpty: false } kept) stack.Held[index] = (piece, part, kept);
            else stack.Held.RemoveAt(index);
        }
    }

    private static void Without(List<Loss> lost, Func<Loss, bool> among, CourseSet courses)
    {
        for (var index = lost.Count - 1; index >= 0; index--)
        {
            if (!among(lost[index]) || lost[index].Courses.Intersect(courses).IsEmpty) continue;
            if (lost[index].Courses.Except(courses) is { IsEmpty: false } still) lost[index] = lost[index] with { Courses = still };
            else lost.RemoveAt(index);
        }
    }
}
