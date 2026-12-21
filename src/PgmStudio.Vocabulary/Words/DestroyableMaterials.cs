namespace PgmStudio.Vocabulary;

/// <summary>The four materials a generated destroyable is built of, as PGM spells them.</summary>
public static class DestroyableMaterials
{
    /// <summary>The materials, default first.</summary>
    public static IReadOnlyList<string> All { get; } = ["obsidian", "emerald block", "gold block", "ender stone"];
}
