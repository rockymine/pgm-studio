namespace PgmStudio.Build.Paint;

/// <summary>What one paint rule lays, and the masks that all have to hold there.</summary>
/// <param name="Material">What the rule lays.</param>
/// <param name="Masks">Where it lays, and with a <see cref="DepthMask"/> how deep.</param>
/// <param name="Id">The rule's name in the layout.</param>
public sealed record PaintRule(TerrainMaterial Material, IReadOnlyList<Mask> Masks, string Id = "")
{
    /// <summary>The water the rule is held to with its reach in blocks, or null.</summary>
    public (string Id, double Reach)? Water { get; init; }

    /// <summary>The fewest connected columns the rule lays on; a smaller patch of it stays unpainted.</summary>
    public int PatchFloor { get; init; }

    /// <summary>How many top courses the rule lays, at least one.</summary>
    public int Depth => Math.Max(1, Masks.OfType<DepthMask>().Select(mask => mask.To ?? int.MaxValue).DefaultIfEmpty(int.MaxValue).Min());
}

/// <summary>The paint rules of a map, laid one after the other.</summary>
/// <param name="Rules">The rules, a later one over an earlier one.</param>
public sealed record PaintRules(IReadOnlyList<PaintRule> Rules);
