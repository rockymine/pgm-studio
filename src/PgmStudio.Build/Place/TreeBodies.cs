using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

/// <summary>The blocks of trees and of copied bodies, offset from the block they stand on.</summary>
public static class TreeBodies
{
    /// <summary>Every block of a tree, each under its foot, its trunk or its crown.</summary>
    public static List<PropBlock> Of(TreeProp tree)
    {
        var blocks = tree.Style.Form == TreeForm.Copied ? Parted(Copied(tree.Style.BodyCells)) : Grown(tree);
        if (blocks.Count == 0) return blocks;
        var lowest = blocks.Min(block => block.Y);
        return blocks.ConvertAll(block => block.Y == lowest ? block with { Part = StampParts.Foot } : block);
    }

    /// <summary>Every block of a copied body but its air, its leaves kept from decaying.</summary>
    public static List<PropBlock> Copied(IEnumerable<(int X, int Y, int Z, int Id, int Data)> body) =>
        [.. body.Where(at => at.Id != Blocks.Air).Select(at => new PropBlock(at.X, at.Y, at.Z, at.Id,
            IsLeaf(at.Id) ? (at.Data & 3) | DressingPalette.LeafNoDecay : at.Data, Buried: false))];

    /// <summary>How far a tree's farthest leaf stands from its trunk.</summary>
    public static double CanopyRadius(TreeProp tree)
    {
        var leaves = tree.Style.Form == TreeForm.Copied
            ? tree.Style.BodyCells.Where(at => IsLeaf(at.Id)).Select(at => new BlockPlace(at.X, at.Y, at.Z))
            : Template(tree).Leaves;
        return leaves.Select(leaf => new Column(leaf.X, leaf.Z).DistanceTo(default)).DefaultIfEmpty(0).Max();
    }

    private static List<PropBlock> Grown(TreeProp tree)
    {
        var (built, timber) = (Template(tree), tree.Style.Timber);
        PropBlock Wood(BlockPlace at, string part) =>
            new(at.X, at.Y, at.Z, timber.LogId, timber.LogData | DressingPalette.LogAllBark, Buried: false, part);
        return
        [
            .. built.Trunk.Distinct().Select(at => Wood(at, StampParts.Trunk)),
            .. built.Limbs.Select(at => Wood(at, StampParts.Crown)),
            .. built.Leaves.Select(at => new PropBlock(at.X, at.Y, at.Z, timber.LeafId, timber.LeafData | DressingPalette.LeafNoDecay,
                Buried: false, StampParts.Crown)),
        ];
    }

    private static List<PropBlock> Parted(List<PropBlock> body)
    {
        var wood = body.Where(block => !IsLeaf(block.Id)).Select(block => (block.X, block.Y, block.Z)).ToHashSet();
        var foot = body.Select(block => block.Y).DefaultIfEmpty(0).Min();
        var underLeaves = body.Where(block => IsLeaf(block.Id)).Select(block => block.Y).DefaultIfEmpty(int.MaxValue).Min();
        var stacked = wood.Where(at => at.Y == foot)
            .SelectMany(at => Enumerable.Range(0, wood.Count).Select(up => (at.X, at.Y + up, at.Z)).TakeWhile(wood.Contains)).ToHashSet();
        return body.ConvertAll(block => block with
        {
            Part = !IsLeaf(block.Id) && (block.Y < underLeaves || stacked.Contains((block.X, block.Y, block.Z))) ? StampParts.Trunk : StampParts.Crown,
        });
    }

    private static TemplateTree Template(TreeProp tree) =>
        TreeTemplate.Build(DressingPalette.SpeciesNamed(tree.Style.Species).ShapeAt(tree.Style.Reach), tree.Seed);

    private static bool IsLeaf(int id) => id is Blocks.Leaves or Blocks.Leaves2;
}
