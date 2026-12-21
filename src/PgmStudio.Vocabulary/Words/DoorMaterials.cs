namespace PgmStudio.Vocabulary;

/// <summary>What a room's doorway is filled with.</summary>
public enum DoorMaterial
{
    /// <summary>An open doorway.</summary>
    Air,
    /// <summary>Cobweb, which a player walks through slowly.</summary>
    Web,
    /// <summary>Solid stained glass in the room's colour.</summary>
    StainedGlass,
    /// <summary>Stained glass panes in the room's colour.</summary>
    StainedGlassPane,
    /// <summary>An oak door.</summary>
    OakDoor,
    /// <summary>A spruce door.</summary>
    SpruceDoor,
    /// <summary>A dark oak door.</summary>
    DarkOakDoor,
}

/// <summary>The door vocabulary: each choice's slug, its label, and the PGM material its block is.</summary>
public static class DoorMaterials
{
    /// <summary>One door choice.</summary>
    /// <param name="Material">The choice itself.</param>
    /// <param name="Slug">The word a stored style spells it with.</param>
    /// <param name="Label">The name a picker offers it under.</param>
    /// <param name="Block">The PGM material of the block it is built of.</param>
    /// <param name="Coloured">Whether it takes the room's colour as its damage value.</param>
    /// <param name="FilterId">The wool room filter that lets a player break it, or null.</param>
    /// <param name="Opens">Whether it is a door leaf a player opens by hand.</param>
    public readonly record struct DoorChoice(
        DoorMaterial Material, string Slug, string Label, string Block, bool Coloured,
        string? FilterId, bool Opens = false);

    /// <summary>Every choice, in enum order, which is the order the wool room filter lists them in.</summary>
    public static readonly IReadOnlyList<DoorChoice> All =
    [
        new(DoorMaterial.Air, "air", "Open", "air", Coloured: false, null),
        new(DoorMaterial.Web, "web", "Cobweb", "web", Coloured: false, "__wr-web"),
        new(DoorMaterial.StainedGlass, "stained-glass", "Stained glass", "stained glass", Coloured: true, "__wr-glass"),
        new(DoorMaterial.StainedGlassPane, "stained-glass-pane", "Glass panes", "stained glass pane", Coloured: true, "__wr-pane"),
        new(DoorMaterial.OakDoor, "oak-door", "Oak door", "wooden door", Coloured: false, null, Opens: true),
        new(DoorMaterial.SpruceDoor, "spruce-door", "Spruce door", "spruce door", Coloured: false, null, Opens: true),
        new(DoorMaterial.DarkOakDoor, "dark-oak-door", "Dark oak door", "dark oak door", Coloured: false, null, Opens: true),
    ];

    /// <summary>The choices a player has to break to pass.</summary>
    public static IEnumerable<DoorChoice> Breakable => All.Where(choice => choice.FilterId is not null);

    public static DoorChoice Of(DoorMaterial material) => All[(int)material];

    public static string Slug(DoorMaterial material) => All[(int)material].Slug;

    /// <summary>Reads a slug; an unknown one is false.</summary>
    public static bool TryParse(string? slug, out DoorMaterial material)
    {
        foreach (var choice in All)
            if (string.Equals(choice.Slug, slug, StringComparison.OrdinalIgnoreCase))
            {
                material = choice.Material;
                return true;
            }
        material = DoorMaterial.StainedGlassPane;
        return false;
    }

    /// <summary>True when <paramref name="slug"/> names a door.</summary>
    public static bool IsKnown(string? slug) => TryParse(slug, out _);
}
