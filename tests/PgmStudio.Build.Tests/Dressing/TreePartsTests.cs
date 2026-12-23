using PgmStudio.Build.Dressing;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests.Dressing;

/// <summary>The part each block of a tree belongs to.</summary>
public sealed class TreePartsTests
{
    private static Dictionary<(int X, int Y, int Z), string?> Parts(TreeStyle style) =>
        TreeBodies.Of(new TreeProp { Id = "t", X = 0, Z = 0, Seed = 5, Style = style }).ToDictionary(block => (block.X, block.Y, block.Z), block => block.Part);

    [Test]
    public async Task Every_species_stands_on_a_foot_with_its_stem_as_trunk_and_its_leaves_as_crown()
    {
        foreach (var species in DressingPalette.Species)
        {
            var tree = new TreeProp { Id = "t", X = 0, Z = 0, Seed = 5, Style = new TreeStyle { Species = species.Name, Height = 14 } };
            var blocks = TreeBodies.Of(tree);

            await Assert.That(blocks.All(block => (block.Part == StampParts.Foot) == (block.Y == 0))).IsTrue();
            await Assert.That(blocks.Where(block => block.Part == StampParts.Trunk).All(block => block.Id == species.Wood.LogId)).IsTrue();
            await Assert.That(blocks.Where(block => block.Id == species.Wood.LeafId).All(block => block.Part == StampParts.Crown)).IsTrue();
            await Assert.That(blocks.Count(block => block.Part == StampParts.Trunk)).IsGreaterThan(species.WideTrunk ? 12 : 3);
        }
    }

    [Test]
    public async Task The_arms_of_a_willow_are_crown()
    {
        var willow = DressingPalette.Species.Single(species => species.Profile == CanopyProfile.Weeping);
        var blocks = TreeBodies.Of(new TreeProp { Id = "t", X = 0, Z = 0, Seed = 5, Style = new TreeStyle { Species = willow.Name, Height = 14 } });

        await Assert.That(blocks.Count(block => block.Id == willow.Wood.LogId && block.Part == StampParts.Crown)).IsGreaterThanOrEqualTo(4);
        await Assert.That(blocks.Where(block => block.Part == StampParts.Trunk).All(block => (block.X, block.Z) == (0, 0))).IsTrue();
    }

    [Test]
    public async Task A_leaning_stem_is_trunk_up_to_its_first_leaf_course()
    {
        var acacia = DressingPalette.Species.Single(species => species.Lean > 0);
        var blocks = TreeBodies.Of(new TreeProp { Id = "t", X = 0, Z = 0, Seed = 5, Style = new TreeStyle { Species = acacia.Name, Height = 14 } });
        var firstLeaves = blocks.Where(block => block.Id == acacia.Wood.LeafId).Min(block => block.Y);

        await Assert.That(blocks.Where(block => block.Part == StampParts.Trunk).Max(block => block.Y)).IsEqualTo(firstLeaves - 1);
        await Assert.That(blocks.Where(block => block.Id == acacia.Wood.LogId && block.Y >= firstLeaves).All(block => block.Part == StampParts.Crown)).IsTrue();
    }

    [Test]
    public async Task The_trunk_of_a_copied_tree_is_its_wood_under_the_leaves_and_the_wood_stacked_on_its_foot()
    {
        const int log = Blocks.Log, leaf = Blocks.Leaves;
        var parts = Parts(new TreeStyle
        {
            Form = TreeForm.Copied,
            Body =
            [
                [0, 0, 0, log, 0], [0, 1, 0, log, 0], [0, 2, 0, log, 0], [0, 3, 0, log, 0], [0, 4, 0, leaf, 0], [0, 5, 0, log, 0],
                [1, 1, 0, log, 0], [1, 2, 0, leaf, 0], [1, 3, 0, log, 0],
            ],
        });

        await Assert.That(parts.Where(at => at.Value == StampParts.Foot).Select(at => at.Key)).IsEquivalentTo([(0, 0, 0)]);
        await Assert.That(parts.Where(at => at.Value == StampParts.Trunk).Select(at => at.Key)).IsEquivalentTo([(0, 1, 0), (0, 2, 0), (0, 3, 0), (1, 1, 0)]);
        await Assert.That(parts.Where(at => at.Value == StampParts.Crown).Select(at => at.Key)).IsEquivalentTo([(0, 4, 0), (0, 5, 0), (1, 2, 0), (1, 3, 0)]);
    }
}
