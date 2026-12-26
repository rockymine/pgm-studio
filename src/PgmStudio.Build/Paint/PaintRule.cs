using PgmStudio.Geom;

namespace PgmStudio.Build.Paint;

/// <summary>A material laid over the top courses of the columns where every one of its masks holds.</summary>
/// <param name="Material">What the rule lays.</param>
/// <param name="Masks">Where it lays, and with a <see cref="DepthMask"/> how deep.</param>
/// <param name="Id">The rule's name in the layout and the build record.</param>
public sealed record PaintRule(TerrainMaterial Material, IReadOnlyList<Mask> Masks, string Id = "")
{
    /// <summary>The fluid or water modifier the rule is held to, or null.</summary>
    public string? Water { get; init; }

    /// <summary>How many top courses the rule lays, at least one.</summary>
    public int Depth => Math.Max(1, Masks.OfType<DepthMask>().Select(mask => mask.Courses).DefaultIfEmpty(int.MaxValue).Min());

    /// <summary>Whether the rule lays over some blocks alone.</summary>
    public bool Picks => Masks.Any(mask => mask is BlockMask);

    /// <summary>Whether the rule may lay over <paramref name="there"/>.</summary>
    public bool Replaces((int Id, int Data) there) => Masks.OfType<BlockMask>().All(mask => mask.Holds(new MaskPosition(default, default, 0, There: there)));

    /// <summary>Whether the rule is held to a stated set of columns.</summary>
    public bool Held => Masks.Any(mask => mask is CellsMask);

    /// <summary>Whether the rule lays on a column, asked at its top course and with its noise read at <paramref name="sample"/>.</summary>
    public bool Meets(Column cell, in ColumnProfile column, Column sample, (int Id, int Data) there = default) =>
        Mask.AllHold(Masks, new MaskPosition(cell, sample, column.SurfaceTop - 1, Slope: column.Slope, There: there));

    /// <summary>The first of <paramref name="rules"/> a column meets, or null, <paramref name="there"/> the block its theme shows.</summary>
    public static PaintRule? First(IReadOnlyList<PaintRule>? rules, Column cell, in ColumnProfile column,
                                   Column sample, (int Id, int Data) there = default)
    {
        if (rules is not { Count: > 0 } || column.Covered || column.Structure) return null;
        foreach (var rule in rules)
            if (rule.Meets(cell, column, sample, there)) return rule;
        return null;
    }
}
