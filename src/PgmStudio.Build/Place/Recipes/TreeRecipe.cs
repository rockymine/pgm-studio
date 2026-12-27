using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds trees grown from a species.</summary>
public static class TreeRecipe
{
    /// <summary>The tree round the column of its foot, each block under its foot, its trunk or its crown.</summary>
    public static Stamp Build(TreeSettings tree)
    {
        var blocks = Grown(tree);
        var lowest = blocks.Select(at => at.Block.Y).DefaultIfEmpty().Min();
        return Stamp.Of(blocks.Select(at => at.Block.Y == lowest ? at with { Part = StampParts.Foot } : at));
    }

    /// <summary>How far the farthest leaf of a built tree stands from its trunk.</summary>
    public static double CanopyRadius(Stamp tree) => tree.Walk(default).SelectMany(owned => owned.Part.Blocks).Where(block => IsLeaf(block.Id))
        .Select(leaf => new Column(leaf.X, leaf.Z).DistanceTo(default)).DefaultIfEmpty(0).Max();

    /// <summary>Whether a block is one of the leaves.</summary>
    public static bool IsLeaf(int id) => id is Blocks.Leaves or Blocks.Leaves2;

    private static List<PartBlock> Grown(TreeSettings tree)
    {
        var (built, timber) = (Template(tree), tree.Style.Timber);
        PartBlock Wood(BlockPlace at, string part) =>
            new(part, new LaidBlock(at.X, at.Y, at.Z, timber.LogId, timber.LogData | DressingPalette.LogAllBark));
        return
        [
            .. built.Trunk.Select(at => Wood(at, StampParts.Trunk)),
            .. built.Limbs.Select(at => Wood(at, StampParts.Crown)),
            .. built.Leaves.Select(at => new PartBlock(StampParts.Crown,
                new LaidBlock(at.X, at.Y, at.Z, timber.LeafId, timber.LeafData | DressingPalette.LeafNoDecay))),
        ];
    }

    private static TemplateTree Template(TreeSettings tree) =>
        TreeTemplate.Build(
            DressingPalette.SpeciesNamed(tree.Style.Species).ShapeAt(tree.Style.Reach) with { Thin = tree.Style.Thinning },
            tree.Seed);
}
