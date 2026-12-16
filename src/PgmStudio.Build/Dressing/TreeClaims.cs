using PgmStudio.Domain;
using PgmStudio.World;

namespace PgmStudio.Build.Dressing;

/// <summary>One standing tree as the world holds it: what to call it, the column its trunk stands on, and every
/// block it landed.</summary>
/// <param name="Owner">The tree's prop and orbit image.</param>
/// <param name="Anchor">The column its trunk stands on.</param>
/// <param name="Blocks">Every block the stamp wrote for it.</param>
public sealed record TreeOutline(StampId Owner, (int X, int Z) Anchor, IReadOnlyList<(int X, int Y, int Z)> Blocks);

/// <summary>Every standing tree's claim, column and course span, asked by the next tree under <see cref="DressingRules.TreesTouch"/>.</summary>
public sealed class TreeClaims
{
    private static readonly (int X, int Z)[] Beside = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly Dictionary<(int X, int Z), List<(int Floor, int TopCourse, int Tree)>> spans = [];
    private readonly List<TreeOutline> trees = [];

    /// <summary>Every tree standing, in the order it was added.</summary>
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

    /// <summary>The first standing tree one of <paramref name="blocks"/> is in or beside by a face, and where, or null.</summary>
    public (TreeOutline Tree, (int X, int Y, int Z) At)? Meets(IEnumerable<(int X, int Y, int Z)> blocks)
    {
        foreach (var block in blocks)
            if (Touching(block) is { } met) return (trees[met.Tree], met.At);
        return null;
    }

    private (int Tree, (int X, int Y, int Z) At)? Touching((int X, int Y, int Z) block)
    {
        var (x, y, z) = block;
        if (spans.TryGetValue((x, z), out var own))
            foreach (var span in own)
                if (y >= span.Floor - 1 && y <= span.TopCourse + 1)
                    return (span.Tree, (x, Math.Clamp(y, span.Floor, span.TopCourse), z));
        foreach (var (dx, dz) in Beside)
            if (spans.TryGetValue((x + dx, z + dz), out var next))
                foreach (var span in next)
                    if (y >= span.Floor && y <= span.TopCourse) return (span.Tree, (x + dx, y, z + dz));
        return null;
    }

    /// <summary>Every pair of trees where a block of the later touches the earlier's claim, once per pair.</summary>
    public static IEnumerable<(TreeOutline First, TreeOutline Second, (int X, int Y, int Z) At)> Meetings(
        IEnumerable<TreeOutline> standing)
    {
        var book = new TreeClaims();
        foreach (var tree in standing)
        {
            var met = new HashSet<int>();
            foreach (var block in tree.Blocks)
                foreach (var found in book.AllTouching(block))
                    if (met.Add(found.Tree)) yield return (book.trees[found.Tree], tree, found.At);
            book.Add(tree);
        }
    }

    private IEnumerable<(int Tree, (int X, int Y, int Z) At)> AllTouching((int X, int Y, int Z) block)
    {
        var (x, y, z) = block;
        if (spans.TryGetValue((x, z), out var own))
            foreach (var span in own)
                if (y >= span.Floor - 1 && y <= span.TopCourse + 1)
                    yield return (span.Tree, (x, Math.Clamp(y, span.Floor, span.TopCourse), z));
        foreach (var (dx, dz) in Beside)
            if (spans.TryGetValue((x + dx, z + dz), out var next))
                foreach (var span in next)
                    if (y >= span.Floor && y <= span.TopCourse) yield return (span.Tree, (x + dx, y, z + dz));
    }
}
