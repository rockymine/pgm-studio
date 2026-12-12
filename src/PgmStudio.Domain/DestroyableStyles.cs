namespace PgmStudio.Domain;

/// <summary>The monument presets: each names a size and, for a cube, a bedrock core, and a goal stating its own
/// <c>size</c> or <c>core</c> overrides the preset's. The pillar is the default, and the block is the one preset
/// with no size of its own.</summary>
public enum DestroyableStyle
{
    /// <summary>1×1×1 — a single block, and the single most common destroyable in the corpus.</summary>
    Pillar1,
    /// <summary>1×2×1.</summary>
    Pillar2,
    /// <summary>1×3×1.</summary>
    Pillar3,
    /// <summary>3×3×3 around a 1×1×1 bedrock core.</summary>
    Cube3,
    /// <summary>4×4×4 around a 2×2×2 bedrock core.</summary>
    Cube4,
    /// <summary>One solid cuboid of the size the goal states, with no core unless it states one.</summary>
    Block,
}

/// <summary>
/// The slug vocabulary for <see cref="DestroyableStyle"/> — the names a board and an intent spell it with.
/// Lives beside the enum, and below both the plan layer and the world stamper, so the string a plan is
/// validated against and the enum the stamper switches on can never name different sets.
/// </summary>
public static class DestroyableStyles
{
    private static readonly Dictionary<string, DestroyableStyle> BySlug = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pillar-1"] = DestroyableStyle.Pillar1,
        ["pillar-2"] = DestroyableStyle.Pillar2,
        ["pillar-3"] = DestroyableStyle.Pillar3,
        ["cube-3"] = DestroyableStyle.Cube3,
        ["cube-4"] = DestroyableStyle.Cube4,
        ["block"] = DestroyableStyle.Block,
    };

    /// <summary>Every style slug, in enum order — the authoring vocabulary.</summary>
    public static IReadOnlyList<string> All { get; } =
        ["pillar-1", "pillar-2", "pillar-3", "cube-3", "cube-4", "block"];

    public static string Slug(DestroyableStyle style) => All[(int)style];

    /// <summary>Resolve a slug, or false when it names no style. Never guesses: an unknown slug is an
    /// authoring error to report, not a value to silently replace with the default.</summary>
    public static bool TryParse(string? slug, out DestroyableStyle style)
    {
        style = ObjectiveDefaults.Style;
        return !string.IsNullOrEmpty(slug) && BySlug.TryGetValue(slug, out style);
    }

    /// <summary>True when <paramref name="slug"/> names a style.</summary>
    public static bool IsKnown(string? slug) => TryParse(slug, out _);
}
