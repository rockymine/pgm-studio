using PgmStudio.Minecraft.Palette;
namespace PgmStudio.Build.Painting;

/// <summary>One block a terrain-paint material may resolve to, with everything a picker needs to show it: the
/// id/data pair a <see cref="SolidMaterial"/> carries, its display <see cref="Name"/>, the <see cref="Group"/> it
/// is offered under, and the <see cref="Hex"/> swatch colour. <para><b>InFamily</b> — Whether <paramref
/// name="Group"/> names a tone family — the unit a pattern is filled from — rather than one of the three
/// sixteen-shade colour families.</para></summary>
public readonly record struct PaintBlock(int Id, int Data, string Name, string Group, string Hex, bool InFamily);

/// <summary>One family, whole — the blocks it holds in the order they are offered, and the <see cref="Rgb"/>
/// the family as a whole reads as. A pattern takes a family as one choice, so the family has to be addressable
/// as one thing rather than as the blocks that happen to share a <see cref="PaintBlock.Group"/>.</summary>
public readonly record struct PaintFamily(string Name, int Rgb, IReadOnlyList<PaintBlock> Blocks)
{
    /// <summary>The family's own colour as a swatch string, in the form <see cref="PaintBlock.Hex"/> uses.</summary>
    public string Hex => $"#{Rgb:x6}";
}

/// <summary>The full cubes a paint picker offers, in families of one tone; a material may name any other block too.</summary>
public static class TerrainPalette
{
    // The families in reading order — green through earth and stone to white — each with the colour it reads as
    // and its blocks ordered light to dark. Shared with the surface analysis, which names a world's ground by
    // this same table: one vocabulary, so what an author paints and what a report measures cannot drift apart.
    private static readonly (string Name, int Rgb, string[] Members)[] Stated =
    [
        ("verdant",   0x4E8A33, [
            "Lime Stained Clay", "Grass Block", "Green Stained Clay", "Green Wool", "Dark Prismarine",
        ]),
        ("spring",    0x78C13A, ["Slime Block", "Lime Wool", "Emerald Block"]),
        ("turquoise", 0x3E9E8C, ["Prismarine", "Prismarine Bricks"]),
        ("loam",      0x5A4126, ["Podzol", "Brown Stained Clay", "Soul Sand", "Dark Oak Planks", "Brown Wool"]),
        ("dirt",      0x8A6743, [
            "Oak Planks", "Jungle Planks", "Light Gray Stained Clay", "Brown Mushroom Cap", "Dirt", "Coarse Dirt",
            "Spruce Planks",
        ]),
        ("brick",     0x9A6250, ["Granite", "Polished Granite", "Bricks", "Hardened Clay", "Pink Stained Clay"]),
        ("rust",      0xA85A28, [
            "Acacia Planks", "Orange Stained Clay", "Red Sand", "Red Sandstone", "Double Red Sandstone Slab:8",
            "Red Stained Clay", "Red Mushroom Cap",
        ]),
        ("sand",      0xD6C894, [
            "Sand", "Birch Planks", "White Stained Clay", "Sandstone", "Smooth Sandstone",
            "Double Sandstone Slab:9", "End Stone", "Brown Mushroom Stem (all sides)", "Brown Mushroom Pores",
        ]),
        ("gold",      0xC6A62F, ["Yellow Wool", "Sponge", "Wet Sponge", "Melon", "Yellow Stained Clay", "Hay Bale"]),
        ("pale stone",0xB4B2AE, ["Diorite", "Polished Diorite"]),
        ("ash",       0x9DA0A0, [
            "Light Gray Wool", "Iron Block", "Clay", "Double Stone Slab:8", "Double Stone Slab",
        ]),
        ("grey stone",0x7C817A, [
            "Stone", "Andesite", "Polished Andesite", "Stone Bricks", "Chiseled Stone Bricks", "Iron Ore",
            "Coal Ore",
        ]),
        ("cobble",    0x767B72, [
            "Gravel", "Cobblestone", "Cracked Stone Bricks", "Mossy Stone Bricks", "Mossy Cobblestone",
        ]),
        ("mauve",     0x8A7A8E, [
            "Mycelium", "Magenta Stained Clay", "Light Blue Stained Clay", "Purple Stained Clay",
        ]),
        ("azure",     0x3B5DA8, ["Blue Wool", "Lapis Lazuli Block", "Blue Stained Clay"]),
        ("slate",     0x5A6066, ["Cyan Stained Clay", "Gray Wool"]),
        ("dark",      0x2E2B2B, [
            "Gray Stained Clay", "Nether Bricks", "Black Stained Clay", "Black Wool", "Coal Block", "Obsidian",
        ]),
        ("ice",       0xA9CBE0, ["Ice", "Packed Ice"]),
        ("bright",    0xE8E9E4, ["Snow Block", "Quartz Block", "Chiseled Quartz Block"]),
    ];

    private static readonly (string Name, int Rgb, (int Id, int Data)[] Blocks)[] Grouped =
        [.. Stated.Select(family => (family.Name, family.Rgb, family.Members.Select(Member).ToArray()))];

    private static (int Id, int Data) Member(string member)
    {
        var parts = member.Split(':');
        var block = Blocks.Named(parts[0]) ?? throw new InvalidOperationException($"the catalogue holds no '{parts[0]}'");
        return (block.Id, parts.Length > 1 ? int.Parse(parts[1]) : block.Data);
    }

    // The sixteen-shade colour families, expanded to all of their damage values below.
    private static readonly (string Group, int Id)[] Shaded =
    [
        ("Stained clay", Blocks.StainedClay),
        ("Wool", Blocks.Wool),
        ("Stained glass", Blocks.StainedGlass),
    ];

    /// <summary>Every offered block, in group order — the tone families first, then the sixteen-shade ones.</summary>
    public static IReadOnlyList<PaintBlock> Paintable { get; } = Build();

    /// <summary>The tone families whole, each addressable as one choice. The sixteen-shade colour families are
    /// not here: they are a shade row, not a ground an author reaches for.</summary>
    public static IReadOnlyList<PaintFamily> Families { get; } = BuildFamilies();

    private static readonly Dictionary<(int Id, int Data), string> FamilyIndex =
        Grouped.SelectMany(family => family.Blocks.Select(block => (block, family.Name)))
               .ToDictionary(entry => entry.block, entry => entry.Name);

    private static readonly Dictionary<string, int> FamilyColour =
        Grouped.ToDictionary(family => family.Name, family => family.Rgb);

    /// <summary>The family a block belongs to, or null for one no family names — a partial block, a fixture, or
    /// simply a block outside the vocabulary.</summary>
    public static string? FamilyOf(int id, int data) =>
        FamilyIndex.TryGetValue((id, data), out var name) ? name : null;

    /// <summary>The colour a family reads as, or <paramref name="fallback"/> for a name that is not one.</summary>
    public static int ColourOf(string family, int fallback = 0xC020C0) =>
        FamilyColour.TryGetValue(family, out var rgb) ? rgb : fallback;

    private static PaintBlock Describe(int id, int data, string group, bool inFamily) =>
        new(id, data, Blocks.Name(id, data), group, Blocks.Hex(id, data), inFamily);

    private static List<PaintBlock> Build()
    {
        var blocks = new List<PaintBlock>();
        var seen = new HashSet<(int, int)>();
        void Offer(int id, int data, string group, bool inFamily)
        {
            if (seen.Add((id, data))) blocks.Add(Describe(id, data, group, inFamily));
        }

        foreach (var (name, _, members) in Grouped)
            foreach (var (id, data) in members) Offer(id, data, name, inFamily: true);
        // After the families, so a shade a family claims keeps that family's group; the shade row reads every
        // damage value of an id regardless of group, so the sixteen stay whole either way.
        foreach (var (group, id) in Shaded)
            for (var data = 0; data < 16; data++) Offer(id, data, group, inFamily: false);
        return blocks;
    }

    private static List<PaintFamily> BuildFamilies() =>
        [.. Grouped.Select(family => new PaintFamily(
            family.Name, family.Rgb,
            [.. family.Blocks.Select(block => Describe(block.Id, block.Data, family.Name, inFamily: true))]))];
}
