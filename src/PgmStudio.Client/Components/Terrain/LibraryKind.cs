using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Components;

/// <summary>One kind of library row: where it is reached and what it is called.</summary>
/// <param name="Slug">The <c>/library/{slug}</c> segment.</param>
/// <param name="Route">The <c>api/{route}</c> stem.</param>
/// <param name="Title">The kind in the plural.</param>
/// <param name="One">The kind in the singular.</param>
/// <param name="Icon">The lucide glyph.</param>
/// <param name="Term">The glossary term of the kind.</param>
/// <param name="DraftPreview">Whether a draft draws at <c>{route}/preview</c>.</param>
/// <param name="Composed">Whether a row answers a composed document at <c>{route}/{id}/json</c>.</param>
public sealed record LibraryKind(
    string Slug, string Route, string Title, string One, string Icon, string Term,
    bool DraftPreview = true, bool Composed = false)
{
    /// <summary>What the kind is, in the glossary's own words, so a kind is defined once.</summary>
    public string Blurb => Glossary.Terms.FirstOrDefault(entry => entry.Term == Term)?.Definition ?? "";
}

/// <summary>The kinds of the library, in the order the rail shows them.</summary>
public static class LibraryKinds
{
    // The route segments as constants, because a switch over a kind needs them at compile time.
    public const string StylesSlug = "styles";
    public const string ThemesSlug = "themes";
    public const string HousesSlug = "houses";
    public const string HousePaintsSlug = "house-paints";
    public const string TreesSlug = "trees";
    public const string BouldersSlug = "boulders";
    public const string BiomesSlug = "biomes";

    public static readonly LibraryKind Styles = new(
        StylesSlug, "styles", "Patterns", "pattern", "paintbrush",
        "pattern",
        DraftPreview: false);

    public static readonly LibraryKind Themes = new(
        ThemesSlug, "themes", "Themes", "theme", "layers",
        "theme",
        Composed: true);

    /// <summary>The forms of houses: their parts and sizes, shown in oak.</summary>
    public static readonly LibraryKind Houses = new(
        HousesSlug, "house-styles", "Houses", "house", "house",
        "house");

    /// <summary>The paints of houses, which lay blocks on the parts of a form.</summary>
    public static readonly LibraryKind HousePaints = new(
        HousePaintsSlug, "house-paints", "House paints", "house paint", "palette",
        "house paint",
        DraftPreview: false);

    /// <summary>A tree is a recipe rather than a placement: what is put on the canvas is a position, and what
    /// stands there is one of these. The three forms are three trees, not one with a switch.</summary>
    public static readonly LibraryKind Trees = new(
        TreesSlug, "tree-styles", "Trees", "tree", "trees",
        "recipe",
        Composed: true);

    public static readonly LibraryKind Boulders = new(
        BouldersSlug, "boulder-styles", "Boulders", "boulder", "mountain",
        "boulder",
        Composed: true);

    /// <summary>A biome field is a recipe like a material is — a kind, a scale and a palette — so it is named
    /// once here and picked wherever it is applied, rather than authored in the phase that applies it. It
    /// places no block: what a row states is which byte each column carries, and the card shows the ground
    /// that byte tints.</summary>
    public static readonly LibraryKind Biomes = new(
        BiomesSlug, "biome-patterns", "Biomes", "biome", "sun",
        "biome");

    public static readonly IReadOnlyList<LibraryKind> All =
        [Styles, Themes, Houses, HousePaints, Trees, Boulders, Biomes];

    /// <summary>The kind a route segment names, or null where it names none.</summary>
    public static LibraryKind? Of(string? slug) =>
        All.FirstOrDefault(kind => string.Equals(kind.Slug, slug, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// What a delete answered, for every library alike: the row is gone, or it is still bound by these
/// compositions. One shape because every caller asks the same question of it — a per-kind return is what let
/// three of the six answer "did it work" in three different ways.
/// </summary>
/// <param name="Deleted">Whether the row is gone.</param>
/// <param name="BoundBy">The compositions still binding it, by name — what an author has to unbind first.</param>
public readonly record struct LibraryDelete(bool Deleted, IReadOnlyList<string> BoundBy)
{
    public static LibraryDelete Gone => new(true, []);

    /// <summary>The request never completed, so nothing is known about what binds the row.</summary>
    public static LibraryDelete Failed => new(false, []);
}
