using PgmStudio.Build.Masks;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>What one paint rule lays, and the masks that all have to hold there.</summary>
/// <param name="Material">What the rule lays, or null for none.</param>
/// <param name="Masks">Where it lays, and with a <see cref="DepthMask"/> how deep.</param>
/// <param name="Id">The rule's name in the layout.</param>
public sealed record PaintRule(TerrainMaterial? Material, IReadOnlyList<Mask> Masks, string Id = "")
{
    /// <summary>The biome the rule gives its columns, or null.</summary>
    public BiomeField? Biome { get; init; }

    /// <summary>Whether the rule states its ground, which it then paints where a shape states its own material too.</summary>
    public bool Outlined { get; init; }

    /// <summary>The blocks it lays into walls, or null.</summary>
    public WallPattern? Pattern { get; init; }

    /// <summary>Whether its patterns and rings count from the shape of each block.</summary>
    public bool FromShape { get; init; }

    /// <summary>What the rule paints by its name, a hall or placed pieces, or null for the ground.</summary>
    public PaintTarget? Target { get; init; }

    /// <summary>What it paints, in words, as the read of the rules answers it.</summary>
    public string Paints { get; init; } = "ground";

    /// <summary>Whether it is laid after everything stands: it is, or comes after, a rule that names a placed piece.</summary>
    public bool Late { get; init; }

    /// <summary>Whether it is laid into the air, after everything else stands.</summary>
    public bool Grows { get; init; }

    /// <summary>Whether it lays any course beside the block a mask looks for, and none counted from the top.</summary>
    public bool Beside => (Pattern is not null || Masks.Any(mask => mask is BlockMask { Not: false, Side: not (MaskSides.At or MaskSides.Across) }
        or BesideMask { Wanted.Not: false }
        or BlockMask { Not: false, Side: MaskSides.At, Of: PieceKinds.Ground, Parts: not null })) && !Masks.Any(mask => mask is DepthMask);

    /// <summary>How many courses under the top it may reach.</summary>
    public int Depth => Beside ? int.MaxValue : Masks.OfType<DepthMask>().Select(mask => mask.To ?? int.MaxValue).DefaultIfEmpty(1).Min();

    /// <summary>The rule without its masks for blocks, or null where one of them looks for a block it needs.</summary>
    public PaintRule? OnDryGround => Masks.Any(mask => mask.Sought is { Not: false }) ? null
        : this with { Masks = [.. Masks.Where(mask => mask.Sought is null)] };

    /// <summary>The fewest connected columns the rule lays on; a smaller patch of it stays unpainted.</summary>
    public int PatchFloor { get; init; }

    /// <summary>What the ground it paints is used as, a word of <see cref="PaintLabels"/>, or null for a finish.</summary>
    public string? Label { get; init; }

    /// <summary>The outline it states on each image, empty where it states none.</summary>
    public IReadOnlyList<PaintedArea> Areas { get; init; } = [];

    /// <summary>The columns its outline covers on every image, none where it states none.</summary>
    public IEnumerable<Column> Covered => Masks.OfType<CellsMask>().SelectMany(mask => mask.Cells);

    /// <summary>The id of what it paints on an image.</summary>
    public PieceId PieceOn(int image) => Grows ? new(PieceKinds.Flora, Id, image) : Label is null ? new(PieceKinds.Paint, TerrainThemeScope.RuleName(Id), image) : new(Label, Id, image);

    /// <summary>The part its blocks are painted as, or null for a finish.</summary>
    public string? Part => Label == PaintLabels.Path ? StampParts.Paving : null;

    /// <summary>The image of the outline a column lies in, or null where it states none.</summary>
    public int? ImageOf(Column cell)
    {
        for (var image = 0; image < Areas.Count; image++)
            if (Areas[image].Ground.Contains(cell)) return image;
        return null;
    }
}

/// <summary>What a paint rule paints by its name.</summary>
/// <param name="Id">The id of a hall or piece, or a kind of piece.</param>
/// <param name="Parts">The parts it names, or null for all of a placed piece.</param>
/// <param name="Placed">Whether it is painted block for block, or as ground.</param>
public sealed record PaintTarget(string Id, IReadOnlyList<string>? Parts, bool Placed);

/// <summary>The outline of a paint rule on one image.</summary>
/// <param name="Ground">The columns it covers.</param>
/// <param name="Line">Its centreline with its width, or null for any other outline.</param>
public sealed record PaintedArea(Columns Ground, Shape? Line = null);

/// <summary>The paint rules of a map, laid one after the other.</summary>
/// <param name="Rules">The rules, a later one over an earlier one.</param>
/// <param name="Stage">The stage they are laid in, a <see cref="BuildStages"/> word.</param>
public sealed record PaintRules(IReadOnlyList<PaintRule> Rules, string Stage = BuildStages.Fluids);
