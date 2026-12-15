using PgmStudio.Domain;
using PgmStudio.World;

namespace PgmStudio.Build.Dressing;

/// <summary>One standing tree as the world holds it: what to call it, the column its trunk stands on, and every
/// block it landed.</summary>
/// <param name="Owner">The tree's prop and orbit image.</param>
/// <param name="Anchor">The column its trunk stands on.</param>
/// <param name="Blocks">Every block the stamp wrote for it.</param>
public sealed record TreeOutline(StampId Owner, (int X, int Z) Anchor, IReadOnlyList<(int X, int Y, int Z)> Blocks);

/// <summary>The blocks every standing tree holds, asked by the next tree: a tree may not put a block on another
/// tree's block or beside one by a face (<see cref="DressingRules.TreesTouch"/>), while blocks meeting at an edge
/// or a corner pass. A lookup costs the asking tree's own blocks, whatever the number of trees standing.</summary>
public sealed class TreeClaims
{
    private static readonly (int X, int Y, int Z)[] Faces =
        [(0, 0, 0), (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    private readonly Dictionary<(int X, int Y, int Z), int> owners = [];
    private readonly List<TreeOutline> trees = [];

    /// <summary>Every tree standing, in the order it was added.</summary>
    public IReadOnlyList<TreeOutline> Trees => trees;

    /// <summary>Record a tree's blocks. A block another tree already holds keeps its first holder.</summary>
    public void Add(TreeOutline tree)
    {
        trees.Add(tree);
        foreach (var block in tree.Blocks) owners.TryAdd(block, trees.Count - 1);
    }

    /// <summary>The first standing tree one of <paramref name="blocks"/> is on or beside by a face, and the
    /// standing tree's block it meets, or null where the blocks stand clear.</summary>
    public (TreeOutline Tree, (int X, int Y, int Z) At)? Meets(IEnumerable<(int X, int Y, int Z)> blocks)
    {
        foreach (var (x, y, z) in blocks)
            foreach (var (dx, dy, dz) in Faces)
                if (owners.TryGetValue((x + dx, y + dy, z + dz), out var held))
                    return (trees[held], (x + dx, y + dy, z + dz));
        return null;
    }

    /// <summary>Every pair of trees in which a block of the later is on or beside a block of the earlier by a
    /// face, once per pair, with the earlier tree's block where they meet.</summary>
    public static IEnumerable<(TreeOutline First, TreeOutline Second, (int X, int Y, int Z) At)> Meetings(
        IEnumerable<TreeOutline> standing)
    {
        var book = new TreeClaims();
        foreach (var tree in standing)
        {
            var met = new HashSet<int>();
            foreach (var (x, y, z) in tree.Blocks)
                foreach (var (dx, dy, dz) in Faces)
                {
                    var at = (x + dx, y + dy, z + dz);
                    if (book.owners.TryGetValue(at, out var held) && met.Add(held))
                        yield return (book.trees[held], tree, at);
                }
            book.Add(tree);
        }
    }
}
