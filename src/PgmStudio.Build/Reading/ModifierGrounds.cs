using PgmStudio.Build.Masks;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The ground the masks of a modifier leave it, by the ids of the shapes they name.</summary>
/// <param name="Floors">The halls whose floor alone it shapes.</param>
/// <param name="Within">The shapes a column has to lie in.</param>
/// <param name="Without">The shapes a column must not lie in.</param>
internal sealed record ModifierGrounds(IReadOnlyList<string> Floors, IReadOnlyList<string> Within, IReadOnlyList<string> Without)
{
    /// <summary>Whether it shapes floors inside halls and no other ground.</summary>
    public bool OnFloors => Floors.Count > 0;

    /// <summary>Every shape a mask names.</summary>
    public IEnumerable<string> Named => Floors.Concat(Within).Concat(Without);

    /// <summary>What the masks of <paramref name="modifier"/> ask.</summary>
    public static ModifierGrounds Of(SketchModifierJson modifier)
    {
        var masks = (modifier.Masks ?? []).Where(mask => mask is { Kind: MaskKinds.Blocks, Of.Length: > 0 }).ToList();
        static bool Floor(MaskJson mask) => mask.Parts?.Contains(StampParts.Floor) == true;
        return new([.. masks.Where(mask => Floor(mask) && !mask.Not).Select(mask => mask.Of!)],
                   [.. masks.Where(mask => !Floor(mask) && !mask.Not).Select(mask => mask.Of!)],
                   [.. masks.Where(mask => !Floor(mask) && mask.Not).Select(mask => mask.Of!)]);
    }

    /// <summary>Whether the shape masks let a column pass.</summary>
    /// <param name="cell">The column.</param>
    /// <param name="cellsOf">The columns of each named shape.</param>
    public bool Passes(Column cell, IReadOnlyDictionary<string, HashSet<Column>> cellsOf) =>
        Within.All(id => cellsOf.TryGetValue(id, out var cells) && cells.Contains(cell))
        && !Without.Any(id => cellsOf.TryGetValue(id, out var cells) && cells.Contains(cell));
}
