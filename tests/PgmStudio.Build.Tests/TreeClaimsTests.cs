using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>
/// Trees are held apart by their blocks: no block of one tree on or beside, by a face, a block of another, while
/// blocks meeting at an edge or a corner pass — <c>DR-TOUCH</c>, asked of what each tree stamps.
/// </summary>
public sealed class TreeClaimsTests
{
    private static (VoxelWorld World, Dictionary<(int X, int Z), int> Top) Meadow()
    {
        var world = new VoxelWorld();
        var top = new Dictionary<(int X, int Z), int>();
        for (var z = 0; z < 80; z++)
        for (var x = 0; x < 80; x++)
        {
            for (var y = 0; y < 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
            world.SetBlock(x, 7, z, Blocks.Grass);
            top[(x, z)] = 8;
        }
        return (world, top);
    }

    private static DressingContext Context(
        Dictionary<(int X, int Z), int> top, IReadOnlyList<PlacedProp> props)
        => new(top, props, (_, _) => null, DressingSymmetry.None);

    private static TreeProp Oak(string id, int x, int z) => new() { Id = id, X = x, Z = z, Seed = 11 };

    /// <summary>A copied tree of one column: three logs and a leaf on top.</summary>
    private static TreeProp Stick(string id, int x, int z) => new()
    {
        Id = id, X = x, Z = z,
        Style = new TreeStyle
        {
            Form = TreeForm.Copied,
            Body = [[0, 0, 0, Blocks.Log, 0], [0, 1, 0, Blocks.Log, 0], [0, 2, 0, Blocks.Log, 0], [0, 3, 0, Blocks.Leaves, 0]],
        },
    };

    /// <summary>Every pair of trees whose blocks coincide or touch by a face, read straight off the outlines.</summary>
    private static List<(string First, string Second)> Touching(IReadOnlyList<TreeOutline> trees)
    {
        var owner = new Dictionary<(int X, int Y, int Z), int>();
        var pairs = new List<(string, string)>();
        for (var i = 0; i < trees.Count; i++)
        {
            var met = new HashSet<int>();
            foreach (var (x, y, z) in trees[i].Blocks)
                foreach (var next in new[] { (x, y, z), (x + 1, y, z), (x - 1, y, z), (x, y + 1, z), (x, y - 1, z), (x, y, z + 1), (x, y, z - 1) })
                    if (owner.TryGetValue(next, out var j) && j != i && met.Add(j))
                        pairs.Add((trees[j].Owner.Unit, trees[i].Owner.Unit));
            foreach (var block in trees[i].Blocks) owner.TryAdd(block, i);
        }
        return pairs;
    }

    /// <summary>A grove asked for at every third block: whatever lands, no two of its trees share or touch a
    /// block by a face, and some of them do stand.</summary>
    [Test]
    public async Task No_two_trees_of_a_dense_grove_share_or_touch_a_block()
    {
        var (world, top) = Meadow();
        var grove = new List<PlacedProp>();
        for (var z = 10; z < 70; z += 3)
        for (var x = 10; x < 70; x += 3)
            grove.Add(new TreeProp { Id = $"t{x}-{z}", X = x, Z = z, Seed = (uint)(x * 31 + z) });

        var placed = Decorator.Decorate(world, Context(top, grove));

        await Assert.That(placed.Trees).IsGreaterThan(10);
        await Assert.That(placed.TreeOutlines.Count).IsEqualTo(placed.Trees);
        await Assert.That(Touching(placed.TreeOutlines)).IsEmpty();
    }

    [Test]
    public async Task Two_trees_meeting_only_at_a_corner_both_stand()
    {
        var (world, top) = Meadow();
        var placed = Decorator.Decorate(world, Context(top, [Stick("first", 40, 40), Stick("second", 41, 41)]));

        await Assert.That(placed.Trees).IsEqualTo(2);
        await Assert.That(placed.Declines).IsEmpty();
    }

    [Test]
    public async Task A_tree_beside_another_by_a_face_is_declined_and_names_it()
    {
        var (world, top) = Meadow();
        var placed = Decorator.Decorate(world, Context(top, [Stick("first", 40, 40), Stick("second", 41, 40)]));

        await Assert.That(placed.Trees).IsEqualTo(1);
        var decline = placed.Declines.Single(finding => finding.SubjectIds.Contains("second"));
        await Assert.That(decline.Rule).IsEqualTo(DressingRules.TreesTouch);
        await Assert.That(decline.Message).Contains("first");
    }

    /// <summary>A trunk under another tree's crown, low enough to meet no leaf, stands: the ground another tree
    /// claims is no bar to a tree.</summary>
    [Test]
    public async Task A_tree_under_another_s_crown_without_touching_it_stands()
    {
        var (world, top) = Meadow();
        var tall = new TreeProp
        {
            Id = "tall", X = 40, Z = 40,
            Style = new TreeStyle
            {
                Form = TreeForm.Copied,
                Body = [.. Enumerable.Range(0, 8).Select(y => new[] { 0, y, 0, Blocks.Log, 0 }),
                        [1, 8, 0, Blocks.Leaves, 0], [2, 8, 0, Blocks.Leaves, 0], [0, 8, 0, Blocks.Leaves, 0]],
            },
        };
        var placed = Decorator.Decorate(world, Context(top, [tall, Stick("under", 42, 40)]));

        await Assert.That(placed.Trees).IsEqualTo(2);
    }

    /// <summary>A tree on a mirror's axis is one tree written at both images, not two trees touching.</summary>
    [Test]
    public async Task A_tree_on_the_axis_is_one_tree()
    {
        var (world, top) = Meadow();
        var symmetry = new DressingSymmetry("mirror_x", 40.5, 40.5);
        await Assert.That(symmetry.ImageCell(40, 20, 1)).IsEqualTo((40, 20));
        var placed = Decorator.Decorate(world, new DressingContext(top, [Oak("axis", 40, 20)], (_, _) => null, symmetry));

        await Assert.That(placed.Trees).IsEqualTo(2);
        await Assert.That(placed.TreeOutlines.Count).IsEqualTo(1);
        await Assert.That(placed.Declines.Any(finding => finding.Rule == DressingRules.TreesTouch)).IsFalse();
    }

    [Test]
    public async Task Meets_answers_a_face_and_passes_an_edge()
    {
        var book = new TreeClaims();
        book.Add(new TreeOutline(new StampId("tree", "a", 0), (0, 0), [(0, 0, 0)]));

        await Assert.That(book.Meets([(1, 0, 0)])).IsNotNull();
        await Assert.That(book.Meets([(0, 0, 0)])).IsNotNull();
        await Assert.That(book.Meets([(1, 1, 0)])).IsNull();
        await Assert.That(book.Meets([(1, 1, 1)])).IsNull();
    }

    [Test]
    public async Task Meetings_names_each_touching_pair_once()
    {
        TreeOutline[] trees =
        [
            new(new StampId("tree", "a", 0), (0, 0), [(0, 0, 0), (0, 1, 0)]),
            new(new StampId("tree", "b", 0), (1, 0), [(1, 0, 0), (1, 1, 0)]),
            new(new StampId("tree", "c", 0), (5, 5), [(5, 0, 5)]),
        ];

        var meetings = TreeClaims.Meetings(trees).ToList();

        await Assert.That(meetings.Count).IsEqualTo(1);
        await Assert.That(meetings[0].First.Owner.Unit).IsEqualTo("a");
        await Assert.That(meetings[0].Second.Owner.Unit).IsEqualTo("b");
    }
}
