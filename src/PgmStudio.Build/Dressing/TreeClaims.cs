using PgmStudio.Domain;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Dressing;

/// <summary>One standing tree as the world holds it: what to call it and every block it landed.</summary>
/// <param name="Owner">The tree's prop and orbit image.</param>
/// <param name="Blocks">Every block the stamp wrote for it.</param>
public sealed record TreeOutline(StampId Owner, IReadOnlyList<(int X, int Y, int Z)> Blocks);

/// <summary>Trees as claims, column and course span, asked by the next tree under <see cref="DressingRules.TreesTouch"/>.</summary>
public sealed class TreeClaims
{
    private static readonly (int X, int Z)[] Beside = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly Dictionary<(int X, int Z), List<(int Floor, int TopCourse, int Tree)>> spans = [];
    private readonly List<TreeOutline> trees = [];

    /// <summary>Every tree added, in the order it was added.</summary>
    public IReadOnlyList<TreeOutline> Trees => trees;

    /// <summary>Record a tree's claim: per column, the lowest and highest course its blocks reach.</summary>
    public void Add(TreeOutline tree)
    {
        trees.Add(tree);
        foreach (var column in tree.Blocks.GroupBy(block => (block.X, block.Z)))
        {
            if (!spans.TryGetValue(column.Key, out var held)) spans[column.Key] = held = [];
            held.Add((column.Min(block => block.Y), column.Max(block => block.Y), trees.Count - 1));
        }
    }

    /// <summary>The first tree added that one of <paramref name="blocks"/> is in or beside by a face, and where, or null.</summary>
    public (TreeOutline Tree, (int X, int Y, int Z) At)? Meets(IEnumerable<(int X, int Y, int Z)> blocks)
    {
        foreach (var block in blocks)
            foreach (var met in Touching(block, cell => Spans(cell)))
                return (trees[met.Tree], met.At);
        return null;
    }

    /// <summary>The first tree in <paramref name="record"/> that one of <paramref name="blocks"/> is in or beside by a face, or null.</summary>
    public static (StampId Tree, (int X, int Y, int Z) At)? Meets(WorldProvenance record, IEnumerable<(int X, int Y, int Z)> blocks)
    {
        foreach (var block in blocks)
            foreach (var met in Touching(block, cell => StandingIn(record, cell)))
                return met;
        return null;
    }

    /// <summary>Every tree among <paramref name="owners"/> standing in <paramref name="record"/>, with every block it owns, in their order.</summary>
    public static IReadOnlyList<TreeOutline> Outlines(WorldProvenance record, IEnumerable<StampId> owners) =>
        [.. record.Placed(owners.Where(owner => owner.Kind == ThingKinds.Tree)).Select(placed => new TreeOutline(placed.Owner,
            [.. placed.Cells.OrderBy(cell => cell.X).ThenBy(cell => cell.Z).SelectMany(cell => record.StackAt(cell.X, cell.Z)
                .Where(claim => claim.Owner == placed.Owner && claim.Courses is not null)
                .SelectMany(claim => claim.Courses!.Value.Courses()).Distinct().Select(y => (cell.X, y, cell.Z)))]))];

    /// <summary>Every pair of trees where a block of the later touches the earlier's claim, once per pair.</summary>
    public static IEnumerable<(TreeOutline First, TreeOutline Second, (int X, int Y, int Z) At)> Meetings(
        IEnumerable<TreeOutline> standing)
    {
        var book = new TreeClaims();
        foreach (var tree in standing)
        {
            var met = new HashSet<int>();
            foreach (var block in tree.Blocks)
                foreach (var found in Touching(block, cell => book.Spans(cell)))
                    if (met.Add(found.Tree)) yield return (book.trees[found.Tree], tree, found.At);
            book.Add(tree);
        }
    }

    private IEnumerable<(int Floor, int TopCourse, int Tree)> Spans((int X, int Z) cell) =>
        spans.TryGetValue(cell, out var held) ? held : [];

    private static IEnumerable<(int Floor, int TopCourse, StampId Tree)> StandingIn(WorldProvenance record, (int X, int Z) cell) =>
        record.StackAt(cell.X, cell.Z).Where(claim => claim is { Owner.Kind: ThingKinds.Tree, Span: not null })
            .Select(claim => (claim.Span!.Value.Floor, claim.Span!.Value.TopCourse, claim.Owner!.Value));

    private static IEnumerable<(T Tree, (int X, int Y, int Z) At)> Touching<T>(
        (int X, int Y, int Z) block, Func<(int X, int Z), IEnumerable<(int Floor, int TopCourse, T Tree)>> spansAt)
    {
        var (x, y, z) = block;
        foreach (var span in spansAt((x, z)))
            if (y >= span.Floor - 1 && y <= span.TopCourse + 1)
                yield return (span.Tree, (x, Math.Clamp(y, span.Floor, span.TopCourse), z));
        foreach (var (dx, dz) in Beside)
            foreach (var span in spansAt((x + dx, z + dz)))
                if (y >= span.Floor && y <= span.TopCourse) yield return (span.Tree, (x + dx, y, z + dz));
    }
}
