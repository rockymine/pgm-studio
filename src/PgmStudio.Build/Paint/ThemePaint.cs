using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Paint;

/// <summary>What a theme lays: its paint rules, a later one over an earlier one.</summary>
/// <param name="Rules">The rules, those of the ground under it first.</param>
public sealed record ThemePaint(IReadOnlyList<PaintRule> Rules)
{
    /// <summary>The id of a rule that lays one material everywhere.</summary>
    public const string Everywhere = "fill";

    /// <summary>The paint of ground without a theme: stone.</summary>
    public static ThemePaint Plain { get; } = Of(new SolidMaterial(Blocks.Stone));

    /// <summary>One material everywhere.</summary>
    public static ThemePaint Of(TerrainMaterial material) => new([new PaintRule(material, [], Everywhere)]);

    /// <summary>These rules laid over those of <paramref name="ground"/>, none kept that a later one covers whole.</summary>
    public ThemePaint Over(ThemePaint ground)
    {
        List<PaintRule> laid = [.. ground.Rules, .. Rules];
        return new([.. laid.Skip(Math.Max(0, laid.FindLastIndex(rule => rule.Masks.Count == 0)))]);
    }
}
