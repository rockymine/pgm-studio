using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Paint;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Overlay;

/// <summary>Cover that grows inside a drawn area: grass, flowers, crops, cacti and lily pads.</summary>
public static class FloraOverlay
{
    private const double FlowersInAPatch = 0.7;

    private static readonly BlockMask OnFertile = new(BlockGroups.Named(BlockGroups.RootingSoil)!.Blocks, Side: MaskSides.Below);
    private static readonly BlockMask OnDirt = On((Blocks.Dirt, null));
    private static readonly BlockMask OnSand = On((Blocks.Sand, null));
    private static readonly BlockMask OnDry = On((Blocks.Sand, null), (Blocks.HardenedClay, null), (Blocks.StainedClay, null));
    private static readonly BlockMask OnMushroomSoil = On((Blocks.Mycelium, null), (Blocks.Dirt, DressingPalette.PodzolData));
    private static readonly BlockMask OnFarmland = On((Blocks.Farmland, null));
    private static readonly BlockMask OnStillWater = On((Blocks.Water, 0), (Blocks.StationaryWater, 0));

    /// <summary>The overlay of an area of cover and of each of its copies, on whatever ground is still free.</summary>
    public static IEnumerable<GroundCover> Of(DressingSite site, PropCopies<FloraProp> copies)
    {
        var (context, area) = (site.Context, copies.Prop);
        var (ground, claims) = (context.GroundFor(area), site.Claims(copies.Prop));
        var drawn = area.Outline is { } outline ? OutlineReader.ShapeOf(outline) : null;
        var lines = context.Cover?.Invoke(PieceKinds.Flora, copies.Pieces[0].Id.Unit, ground);
        var barred = new Dictionary<string, List<Column>>(StringComparer.Ordinal);
        var covers = copies.Pieces.Zip(copies.Carries, (piece, carry) =>
        {
            var cells = CellsOf(drawn, carry).OrderBy(cell => cell.Z).ToList();
            var open = new HashSet<Column>();
            foreach (var cell in cells)
                if (lines?.Invoke(cell) is not { } line) open.Add(cell);
                else (barred.TryGetValue(line, out var held) ? held : barred[line] = []).Add(cell);
            return new GroundCover(piece, cells, ground, Entries(area.Spec, area.Seed, new CellsMask(cells.Where(cell => context.AllowsCover(cell.X, cell.Z)).ToHashSet())))
            {
                Masks = [new CellsMask(open), new ClaimMask(claims)],
            };
        }).ToList();
        if (barred.Count > 0 && covers.All(cover => cover.Masks.OfType<CellsMask>().First().Cells.Count == 0))
        {
            var (line, columns) = barred.MaxBy(held => held.Value.Count);
            var unit = copies.Pieces[0].Id.Unit;
            site.Answers.Add(new Finding(DressingRules.PlacementLine,
                $"flora '{unit}' holds no plant: its columns are barred, {Wording.Count(columns.Count, "column", "columns")} of them by '{line}', first at ({columns[0].X}, {columns[0].Z})",
                Severity.Complaint, Subjects: [unit]) { Name = line });
        }
        return covers;
    }

    private static IEnumerable<Column> CellsOf(Shape? drawn, Frame carry) =>
        drawn is null ? [] : drawn.Kind == ShapeKind.Point ? drawn.Cells().Select(carry.ToMap)
            : Shape.Inside([.. drawn.Outline.Select(point => carry.ToMap(point[0], point[1])).Select(point => new[] { point.X, point.Z })]);

    /// <summary>What a cover grows, in the order a position is asked.</summary>
    /// <param name="flora">The cover and its shares.</param>
    /// <param name="seed">The seed of its area.</param>
    /// <param name="tall">Where cover may hide a player.</param>
    public static IReadOnlyList<CoverEntry> Entries(FloraSpec flora, uint seed, Mask tall)
    {
        var grown = new ClumpMask(flora.Coverage, flora.Scale, flora.Octaves, seed);
        CoverEntry Wild(IReadOnlyList<Plant> plants, uint draw, params Mask[] masks) =>
            new([.. masks, grown], position => plants[(int)(PatternNoise.Unit(position.Sample.X, position.Sample.Z, draw) * plants.Count) % plants.Count].Courses);
        CoverEntry One(Plant plant, params Mask[] masks) => Wild([plant], 0, masks) with { Carried = plant.Tall ? [tall] : [], Whole = plant.Tall };
        return
        [
            new([OnStillWater, new PatchMask(flora.LilyShare, flora.Scale, seed + 55), grown], _ => [Blocks.LilyPad]),
            new([OnFarmland, new DrawMask(flora.CropShare, seed + 91)], position => Crop(flora, seed, position.Sample)),
            Wild(DressingPalette.Mushrooms, seed + 52, OnMushroomSoil, new DrawMask(flora.MushroomShare, seed + 51)),
            new([OnSand, new DrawMask(flora.CactusShare, seed + 81), grown], position => CactusOf(seed, position.Sample))
            {
                Carried = [tall, new LoneDrawMask(flora.CactusShare, seed + 81), new OpenSidesMask(BlockTag.Growing | BlockTag.Liquid)],
            },
            One(DressingPalette.DeadBush, OnDry, new DrawMask(flora.DeadBushShare, seed + 71)),
            One(DressingPalette.LargeFern, OnFertile, new DrawMask(flora.TallShare, seed + 61), new DrawMask(flora.FernShare, seed + 62)),
            One(DressingPalette.TallGrass, OnFertile, new DrawMask(flora.TallShare, seed + 61)),
            Wild(DressingPalette.Flowers, seed + 88,
                OnFertile, new PatchMask(flora.FlowerShare, flora.FlowerScale, seed + 33), new DrawMask(FlowersInAPatch, seed + 44)),
            One(DressingPalette.DeadBush, OnDirt, new DrawMask(flora.DeadBushShare, seed + 71)),
            One(DressingPalette.Fern, OnFertile, new DrawMask(flora.FernShare, seed + 21)),
            One(DressingPalette.Grass, OnFertile),
        ];
    }

    private static IReadOnlyList<BlockState> CactusOf(uint seed, Column sample) =>
        [.. Enumerable.Repeat<BlockState>(Blocks.Cactus, 1 + (int)(PatternNoise.Unit(sample.X, sample.Z, seed + 82) * DressingPalette.CactusTallest))];

    private static IReadOnlyList<BlockState> Crop(FloraSpec flora, uint seed, Column sample)
    {
        IReadOnlyList<string> crops = flora.Crops is { Count: > 0 } named ? named : [CropKinds.Wheat];
        var plot = Column.CellHolding(sample.X, sample.Z, Math.Max(1, flora.Scale));
        var pick = (int)(PatternNoise.Unit(plot.X, plot.Z, seed + 92) * crops.Count) % crops.Count;
        if (DressingPalette.CropBlock(crops[pick]) is not { } block) return [];

        var stage = (int)Math.Round(Math.Clamp(flora.Ripeness, 0, 1) * DressingPalette.CropRipe, MidpointRounding.AwayFromZero)
            + (int)(PatternNoise.Unit(plot.X, plot.Z, seed + 93) * 3) - 1;
        if (PatternNoise.Unit(sample.X, sample.Z, seed + 94) < 0.2) stage -= 1;
        return [(block, Math.Clamp(stage, 0, DressingPalette.CropRipe))];
    }

    private static BlockMask On(params (int Id, int? Data)[] blocks) => new(blocks, Side: MaskSides.Below);
}

/// <summary>Clumps of cover, thinner on ground that takes less.</summary>
/// <param name="Coverage">The share of the columns that pass on fertile ground.</param>
/// <param name="Scale">The width of a clump in blocks.</param>
/// <param name="Octaves">The layers of noise a clump is made of.</param>
/// <param name="Seed">The clumps' seed.</param>
public sealed record ClumpMask(double Coverage, int Scale, int Octaves, uint Seed) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position)
    {
        var (x, z) = position.Sample;
        var share = Math.Clamp(Coverage * DressingPalette.SoilShare(position.Below.Id, position.Below.Data), 0, 1);
        var clump = PatternNoise.Field(x, z, Seed, Scale, Octaves, PatternNoise.NoiseShape.Plain);
        return PatternNoise.Unit(x, z, Seed + 17) < share + Math.Min(share, 1 - share) * (clump - 0.5);
    }
}

/// <summary>Ground no other prop claims, and water a fluid shares with flora.</summary>
/// <param name="Claims">Who holds the ground.</param>
public sealed record ClaimMask(GroundClaims.LayerClaims Claims) : Mask
{
    private static readonly BlockGroup Water = BlockGroups.Named(BlockGroups.Water)!;

    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) => Claims.At(position.Cell.X, position.Cell.Z) is not { } holder
        || (holder.Kind == ClaimKind.Fluid && Water.Holds(position.Below.Id, position.Below.Data));
}
