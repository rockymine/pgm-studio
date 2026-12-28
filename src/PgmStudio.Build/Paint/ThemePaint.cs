using PgmStudio.Build.Masks;
using PgmStudio.Build.Overlay;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>What a theme lays: its paint rules, a later one over an earlier one.</summary>
/// <param name="Rules">The rules, those of the ground under it first.</param>
/// <param name="PatchFloor">The fewest connected columns of one surface it keeps.</param>
public sealed record ThemePaint(IReadOnlyList<PaintRule> Rules, int PatchFloor = ThemePaint.LeastPatch)
{
    /// <summary>The fewest connected columns of one surface a theme keeps.</summary>
    public const int LeastPatch = 12;

    private const double WithCorners = 1.5;

    /// <summary>The snow the theme lays, or null for none.</summary>
    public SnowFall? Snow { get; init; }

    /// <summary>The paint of ground without a theme: stone.</summary>
    public static ThemePaint Plain { get; } = Of(TerrainTheme.Default);

    /// <summary>The rules a stored theme stands for.</summary>
    public static ThemePaint Of(TerrainTheme theme)
    {
        static Mask Air(double within, bool not = false) => new BlockMask([(Blocks.Air, null)], Side: MaskSides.Beside, Within: within, Not: not);
        static Mask Void(double within, bool not = false) => new BlockMask([], ThingWords.Void, MaskSides.Beside, within, not);
        Mask Edge(bool not = false) => theme.RimEdges == RimEdges.Void ? Void(WithCorners, not) : Air(WithCorners, not);
        var rules = new List<PaintRule> { new(theme.Fill, [], ThemeBuckets.Fill) };
        if (theme.WallEnabled) rules.Add(new(theme.Wall, [theme.WallOnTerrainFaces ? Air(1) : Void(1)], ThemeBuckets.Wall));
        if (theme.Surface.Enabled)
        {
            void Surface(params Mask[] masks) => rules.Add(new(theme.Surface.Material, theme.Rim.Enabled ? [.. masks, Edge(not: true)] : masks, ThemeBuckets.Surface));
            if (theme.Surface.Soil is not { Count: > 0 } soil) Surface(new DepthMask(To: Math.Max(1, theme.Surface.Depth)));
            else
                foreach (var (from, step) in soil.Select((step, at) => (at == 0 ? (int?)null : soil[at - 1].Below, step)))
                    if (step.Depth > 0) Surface(new DepthMask(To: step.Depth), new SlopeMask(from, step.Below - 1));
        }
        if (theme.Rim.Enabled) rules.Add(new(theme.Rim.Material, [new DepthMask(To: Math.Max(1, theme.Rim.Depth)), Edge()], ThemeBuckets.Rim));
        if (theme.Bedrock is not { Relative: false, Value: 1 })
            rules.Add(new(new SolidMaterial(Blocks.Bedrock),
                [theme.Bedrock.Relative ? new DepthMask(From: theme.Bedrock.Value + 1) : new HeightMask(To: theme.Bedrock.Value - 1)], BedrockRule));
        return new ThemePaint(rules, theme.PatchFloor ?? LeastPatch) { Snow = theme.Snow };
    }

    private const string BedrockRule = "bedrock";
}
