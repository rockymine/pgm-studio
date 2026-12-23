using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds trees, grown from a species or copied block for block.</summary>
public static class TreeRecipe
{
    /// <summary>The tree round the column of its foot, each block under its foot, its trunk or its crown.</summary>
    public static Stamp Build(TreeSettings tree)
    {
        var blocks = tree.Style.Form == TreeForm.Copied ? Parted([.. SchematicRecipe.Blocks(tree.Style.BodyCells)]) : Grown(tree);
        var lowest = blocks.Select(at => at.Block.Y).DefaultIfEmpty().Min();
        return Stamp.Of(blocks.Select(at => at.Block.Y == lowest ? at with { Part = StampParts.Foot } : at));
    }

    /// <summary>How far a tree's farthest leaf stands from its trunk.</summary>
    public static double CanopyRadius(TreeSettings tree)
    {
        var leaves = tree.Style.Form == TreeForm.Copied
            ? tree.Style.BodyCells.Where(at => IsLeaf(at.Id)).Select(at => new Column(at.X, at.Z))
            : Template(tree).Leaves.Select(at => at.Column);
        return leaves.Select(leaf => leaf.DistanceTo(default)).DefaultIfEmpty(0).Max();
    }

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

    private static List<PartBlock> Parted(List<LaidBlock> body)
    {
        var wood = body.Where(block => !IsLeaf(block.Id)).Select(block => (block.X, block.Y, block.Z)).ToHashSet();
        var foot = body.Select(block => block.Y).DefaultIfEmpty(0).Min();
        var underLeaves = body.Where(block => IsLeaf(block.Id)).Select(block => block.Y).DefaultIfEmpty(int.MaxValue).Min();
        var stacked = wood.Where(at => at.Y == foot)
            .SelectMany(at => Enumerable.Range(0, wood.Count).Select(up => (at.X, at.Y + up, at.Z)).TakeWhile(wood.Contains)).ToHashSet();
        return body.ConvertAll(block => new PartBlock(
            !IsLeaf(block.Id) && (block.Y < underLeaves || stacked.Contains((block.X, block.Y, block.Z))) ? StampParts.Trunk : StampParts.Crown, block));
    }

    private static TemplateTree Template(TreeSettings tree) =>
        TreeTemplate.Build(DressingPalette.SpeciesNamed(tree.Style.Species).ShapeAt(tree.Style.Reach), tree.Seed);
}
