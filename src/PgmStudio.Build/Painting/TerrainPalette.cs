using PgmStudio.Geom;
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

    private static readonly Dictionary<string, int> FamilyColour =
        BlockGroups.Tones.ToDictionary(family => family.Name, family => family.Rgb!.Value);

    /// <summary>The colour a family reads as, or <paramref name="fallback"/> for a name that is not one.</summary>
    public static int ColourOf(string family, int fallback = 0xC020C0) =>
        FamilyColour.TryGetValue(family, out var rgb) ? rgb : fallback;

    private static PaintBlock Describe(int id, int data, string group, bool inFamily) =>
        new(id, data, Blocks.Name(id, data), group, Blocks.Hex(id, data), inFamily);

    private static List<PaintBlock> Build()
    {
        var blocks = new List<PaintBlock>();
        var seen = new HashSet<Column>();
        void Offer(int id, int data, string group, bool inFamily)
        {
            if (seen.Add((id, data))) blocks.Add(Describe(id, data, group, inFamily));
        }

        foreach (var family in BlockGroups.Tones)
            foreach (var (id, data) in family.Blocks) Offer(id, data ?? 0, family.Name, inFamily: true);
        // After the families, so a shade a family claims keeps that family's group; the shade row reads every
        // damage value of an id regardless of group, so the sixteen stay whole either way.
        foreach (var (group, id) in Shaded)
            for (var data = 0; data < 16; data++) Offer(id, data, group, inFamily: false);
        return blocks;
    }

    private static List<PaintFamily> BuildFamilies() =>
        [.. BlockGroups.Tones.Select(family => new PaintFamily(
            family.Name, family.Rgb!.Value,
            [.. family.Blocks.Select(block => Describe(block.Id, block.Data ?? 0, family.Name, inFamily: true))]))];
}
