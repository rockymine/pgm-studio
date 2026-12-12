namespace PgmStudio.Domain;

/// <summary>The destroyable structure families worth generating. The pillar is the default.</summary>
public enum DestroyableStyle
{
    /// <summary>1×1×1 — a single block, and the single most common destroyable in the corpus.</summary>
    Pillar1,
    /// <summary>1×2×1.</summary>
    Pillar2,
    /// <summary>1×3×1.</summary>
    Pillar3,
    /// <summary>3×3×3, optionally hollowed by a 1×1×1 bedrock centre.</summary>
    Cube3,
    /// <summary>4×4×4, optionally hollowed by a 2×2×2 bedrock centre.</summary>
    Cube4,
    /// <summary>A 3×3 plus-section column: 5 blocks a layer, corners left open.</summary>
    ColumnPlus,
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
        ["column-plus"] = DestroyableStyle.ColumnPlus,
    };

    /// <summary>Every stamped form's slug, in enum order — the forms a picker offers.</summary>
    public static IReadOnlyList<string> All { get; } =
        ["pillar-1", "pillar-2", "pillar-3", "cube-3", "cube-4", "column-plus"];

    /// <summary>The form of a monument the board's own ground lays: the studio stamps nothing for it, and the
    /// intent states its box. It names no <see cref="DestroyableStyle"/>, because there is no structure to
    /// build.</summary>
    public const string Laid = "laid";

    /// <summary>True when <paramref name="slug"/> is <see cref="Laid"/>.</summary>
    public static bool IsLaid(string? slug) => string.Equals(slug, Laid, StringComparison.OrdinalIgnoreCase);

    public static string Slug(DestroyableStyle style) => All[(int)style];

    /// <summary>Resolve a slug, or false when it names no style. Never guesses: an unknown slug is an
    /// authoring error to report, not a value to silently replace with the default.</summary>
    public static bool TryParse(string? slug, out DestroyableStyle style)
    {
        style = ObjectiveDefaults.Style;
        return !string.IsNullOrEmpty(slug) && BySlug.TryGetValue(slug, out style);
    }

    /// <summary>True when <paramref name="slug"/> names a stamped form or is <see cref="Laid"/>.</summary>
    public static bool IsKnown(string? slug) => TryParse(slug, out _) || IsLaid(slug);
}
