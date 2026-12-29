namespace PgmStudio.Minecraft.Palette;

/// <summary>Blocks that belong together under one name.</summary>
public sealed class BlockGroup
{
    private const int DataCount = 16;

    private readonly bool[] held = new bool[Palette.Blocks.IdCount * DataCount];

    internal BlockGroup(string name, IReadOnlyList<(int Id, int? Data)> blocks, int? rgb = null)
    {
        (Name, Blocks, Rgb) = (name, blocks, rgb);
        foreach (var (id, data) in blocks)
            for (var each = data ?? 0; each <= (data ?? DataCount - 1); each++) held[id * DataCount + each] = true;
    }

    /// <summary>The name a criterion and a mask ask for it by.</summary>
    public string Name { get; }

    /// <summary>Its blocks in order; one without data belongs in every variant.</summary>
    public IReadOnlyList<(int Id, int? Data)> Blocks { get; }

    /// <summary>The colour a tone reads as, or null for a group that is no tone.</summary>
    public int? Rgb { get; }

    /// <summary>Whether the block belongs to the group.</summary>
    public bool Holds(int id, int data) => (uint)id < Palette.Blocks.IdCount && held[id * DataCount + (data & (DataCount - 1))];
}

/// <summary>The named groups of the block catalogue.</summary>
public static class BlockGroups
{
    /// <summary>What a tree and a plant root in.</summary>
    public const string RootingSoil = "rooting soil";

    /// <summary>What land looks like where nobody built: grass, earth, sand, gravel and snow.</summary>
    public const string NaturalGround = "natural ground";

    /// <summary>What wears a dye, as the paint of a team's land does.</summary>
    public const string TeamColours = "team colours";

    /// <summary>What snow may lie on.</summary>
    public const string CarriesSnow = "ground that carries snow";

    /// <summary>Snow, whole or in layers.</summary>
    public const string Snow = "snow";

    /// <summary>Water, still or flowing; for water and lava together ask BlockTag.Liquid.</summary>
    public const string Water = "water";

    /// <summary>Lava, still or flowing; for water and lava together ask BlockTag.Liquid.</summary>
    public const string Lava = "lava";

    /// <summary>Every block that fills its cube and covers what is under it.</summary>
    public const string Full = "full blocks";

    /// <summary>Every stair.</summary>
    public const string Stairs = "stairs";

    /// <summary>Every single slab.</summary>
    public const string Slabs = "slabs";

    /// <summary>The planks of every wood.</summary>
    public const string Planks = "planks";

    /// <summary>The tones of stone that read as one grey beside each other.</summary>
    public const string Greys = "grey";

    private static readonly string[] GreyTones = ["ash", "grey stone", "cobble"];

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

    /// <summary>The blocks of one tone each, a block in one tone at most.</summary>
    public static IReadOnlyList<BlockGroup> Tones { get; } =
        [.. Stated.Select(tone => new BlockGroup(tone.Name, [.. tone.Members.Select(Member)], tone.Rgb))];

    /// <summary>Every group.</summary>
    public static IReadOnlyList<BlockGroup> All { get; } =
    [
        new(RootingSoil, [(Blocks.Grass, null), (Blocks.Dirt, null)]),
        new(NaturalGround, [(Blocks.Grass, null), (Blocks.Dirt, null), (Blocks.Sand, null), (Blocks.Gravel, null), (Blocks.SnowLayer, null), (Blocks.SnowBlock, null)]),
        new(TeamColours, Every(BlockTag.Dyed)),
        new(CarriesSnow, [.. Every(BlockTag.Full), (Blocks.SnowLayer, null)]),
        new(Snow, [(Blocks.SnowLayer, null), (Blocks.SnowBlock, null)]),
        new(Full, Every(BlockTag.Full)),
        new(Water, [(Blocks.Water, null), (Blocks.StationaryWater, null)]),
        new(Lava, [(Blocks.Lava, null), (Blocks.StationaryLava, null)]),
        new(Stairs, Every(BlockTag.Stair)),
        new(Slabs, Every(BlockTag.Slab)),
        new(Planks, [(Blocks.Planks, null)]),
        new(Greys, [.. Tones.Where(tone => GreyTones.Contains(tone.Name)).SelectMany(tone => tone.Blocks)]),
        .. Tones,
    ];

    private static readonly Dictionary<string, BlockGroup> ByName = All.ToDictionary(group => group.Name, StringComparer.Ordinal);

    private static readonly Dictionary<(int Id, int Data), BlockGroup> ToneByBlock =
        Tones.SelectMany(tone => tone.Blocks.Select(block => (Block: (block.Id, block.Data ?? 0), Tone: tone))).ToDictionary(entry => entry.Block, entry => entry.Tone);

    /// <summary>The group called <paramref name="name"/>, or null.</summary>
    public static BlockGroup? Named(string? name) => name is null ? null : ByName.GetValueOrDefault(name);

    /// <summary>The tone of a block, or null for one that has none.</summary>
    public static BlockGroup? ToneOf(int id, int data) => ToneByBlock.GetValueOrDefault((id, data));

    /// <summary>The tone a block reads as, with one grey and planks apart from earth, or null.</summary>
    public static string? LooksLike(int id, int data) => ToneOf(id, data) is not { } tone ? null
        : id == Blocks.Planks ? $"{tone.Name} wood" : GreyTones.Contains(tone.Name) ? Greys : tone.Name;

    private static IReadOnlyList<(int Id, int? Data)> Every(BlockTag tag) => [.. Blocks.Ids(tag).Distinct().Select(id => (id, (int?)null))];

    private static (int Id, int? Data) Member(string member)
    {
        var parts = member.Split(':');
        var block = Blocks.Named(parts[0]) ?? throw new InvalidOperationException($"the catalogue holds no '{parts[0]}'");
        return (block.Id, parts.Length > 1 ? int.Parse(parts[1]) : block.Data);
    }

    /// <summary>Blocks that mark a build region where they lie on the world floor, and are ground anywhere higher.</summary>
    public static readonly IReadOnlySet<int> FloorMarkerIds = new HashSet<int>(
        Named(Water)!.Blocks.Select(block => block.Id)) { Palette.Blocks.StainedGlass };

    /// <summary>The highest Y a marker counts at: maps write its cuboid <c>y = 0..1</c>.</summary>
    public const int FloorMarkerMaxY = 1;

    /// <summary>Whether a block is a build-region marker where it lies.</summary>
    public static bool IsFloorMarker(int id, int y) => y <= FloorMarkerMaxY && FloorMarkerIds.Contains(id);

    /// <summary>Whether a segment of ground passes over a block, as over one a player walks through.</summary>
    public static bool SegmentExclude(int id) =>
        Palette.Blocks.Is(id, BlockTag.Passed) || id is Palette.Blocks.Barrier;

    /// <summary>Whether a block is ground a player stands on.</summary>
    public static bool IsSolid(int id, int y) => id != 0 && !SegmentExclude(id) && !IsFloorMarker(id, y);

    /// <summary>Whether a block at y=0 keeps its column from the void and is no ground.</summary>
    public static bool IsFloorMark(int id) => id != 0 && !IsSolid(id, 0);
}
