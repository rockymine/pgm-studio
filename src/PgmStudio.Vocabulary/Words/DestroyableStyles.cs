namespace PgmStudio.Vocabulary;

/// <summary>The monument presets, each a size and a core that a goal's own size or core overrides.</summary>
public enum DestroyableStyle
{
    /// <summary>One block.</summary>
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

/// <summary>The words a board and an intent spell a <see cref="DestroyableStyle"/> with.</summary>
public static class DestroyableStyles
{
    /// <summary>Every word, in enum order.</summary>
    public static IReadOnlyList<string> All { get; } =
        ["pillar-1", "pillar-2", "pillar-3", "cube-3", "cube-4", "block"];

    /// <summary>The style's word.</summary>
    public static string Slug(DestroyableStyle style) => All[(int)style];

    /// <summary>Reads a word in any case; an unknown one is false.</summary>
    public static bool TryParse(string? slug, out DestroyableStyle style)
    {
        for (var at = 0; at < All.Count; at++)
            if (string.Equals(All[at], slug, StringComparison.OrdinalIgnoreCase))
            {
                style = (DestroyableStyle)at;
                return true;
            }
        style = default;
        return false;
    }

    /// <summary>Whether <paramref name="slug"/> names a style.</summary>
    public static bool IsKnown(string? slug) => TryParse(slug, out _);
}
