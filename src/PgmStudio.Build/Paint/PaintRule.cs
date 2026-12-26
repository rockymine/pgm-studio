using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>What one paint rule lays, and the masks that all have to hold there.</summary>
/// <param name="Material">What the rule lays.</param>
/// <param name="Masks">Where it lays, and with a <see cref="DepthMask"/> how deep.</param>
/// <param name="Id">The rule's name in the layout.</param>
public sealed record PaintRule(TerrainMaterial Material, IReadOnlyList<Mask> Masks, string Id = "")
{
    /// <summary>Whether the rule states its ground, which it then paints where a shape states its own material too.</summary>
    public bool Outlined { get; init; }

    /// <summary>Whether it lays any course beside the block a mask looks for, and none counted from the top.</summary>
    public bool Beside => Masks.Any(mask => mask is BlockMask { Not: false, Side: not MaskSides.At }) && !Masks.Any(mask => mask is DepthMask);

    /// <summary>How many courses under the top it may reach.</summary>
    public int Depth => Beside ? int.MaxValue : Masks.OfType<DepthMask>().Select(mask => mask.To ?? int.MaxValue).DefaultIfEmpty(1).Min();

    /// <summary>Whether a mask looks for blocks the map has only once its caves and its water stand.</summary>
    public bool LooksRound => Masks.Any(mask => mask is BlockMask);

    /// <summary>The fewest connected columns the rule lays on; a smaller patch of it stays unpainted.</summary>
    public int PatchFloor { get; init; }

}

/// <summary>The paint rules of a map, laid one after the other.</summary>
/// <param name="Rules">The rules, a later one over an earlier one.</param>
public sealed record PaintRules(IReadOnlyList<PaintRule> Rules);
