using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

/// <summary>The blocks of trees and of copied bodies, offset from the block they stand on.</summary>
public static class TreeBodies
{
    /// <summary>Every block of a tree.</summary>
    public static List<PropBlock> Of(TreeProp tree)
    {
        if (tree.Style.Form == TreeForm.Copied) return Copied(tree.Style.BodyCells);
        var built = Template(tree);
        var (wood, timber) = (built.Wood.ToHashSet(), tree.Style.Timber);
        return
        [
            .. wood.Select(at => new PropBlock(at.X, at.Y, at.Z, timber.LogId, timber.LogData | DressingPalette.LogAllBark, Buried: false)),
            .. built.Leaves.Where(at => !wood.Contains(at))
                .Select(at => new PropBlock(at.X, at.Y, at.Z, timber.LeafId, timber.LeafData | DressingPalette.LeafNoDecay, Buried: false)),
        ];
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

    private static TemplateTree Template(TreeProp tree) =>
        TreeTemplate.Build(DressingPalette.SpeciesNamed(tree.Style.Species).ShapeAt(tree.Style.Reach), tree.Seed);

    private static bool IsLeaf(int id) => id is Blocks.Leaves or Blocks.Leaves2;
}
