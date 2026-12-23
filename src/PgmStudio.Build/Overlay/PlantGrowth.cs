using PgmStudio.Build.Dressing;
using PgmStudio.Build.Paint;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Overlay;

/// <summary>Plants of one kind and where they grow.</summary>
/// <param name="Plants">The plants one is drawn from, evenly.</param>
/// <param name="Draw">The seed of that draw.</param>
/// <param name="Masks">Where they grow.</param>
public sealed record PlantGrowth(IReadOnlyList<Plant> Plants, uint Draw, IReadOnlyList<Mask> Masks)
{
    private static readonly BlockMask OnFertile = new(BlockGroups.Named(BlockGroups.RootingSoil)!.Blocks, Below: true);
    private static readonly BlockMask OnDirt = Ground((Blocks.Dirt, null));
    private static readonly BlockMask OnSand = Ground((Blocks.Sand, null));
    private static readonly BlockMask OnDry = Ground((Blocks.Sand, null), (Blocks.HardenedClay, null), (Blocks.StainedClay, null));
    private static readonly BlockMask OnMushroomSoil = Ground((Blocks.Mycelium, null), (Blocks.Dirt, DressingPalette.PodzolData));

    private const double FlowersInAPatch = 0.7;

    /// <summary>What a cover grows wild, in the order a position is asked.</summary>
    /// <param name="flora">The cover and its shares.</param>
    /// <param name="seed">The seed of its area.</param>
    public static IReadOnlyList<PlantGrowth> Of(FloraSpec flora, uint seed) =>
    [
        new(DressingPalette.Mushrooms, seed + 52, [OnMushroomSoil, new DrawMask(flora.MushroomShare, seed + 51)]),
        One(DressingPalette.Cactus, OnSand, new DrawMask(flora.CactusShare, seed + 81)),
        One(DressingPalette.DeadBush, OnDry, new DrawMask(flora.DeadBushShare, seed + 71)),
        One(DressingPalette.LargeFern, OnFertile, new DrawMask(flora.TallShare, seed + 61), new DrawMask(flora.FernShare, seed + 62)),
        One(DressingPalette.TallGrass, OnFertile, new DrawMask(flora.TallShare, seed + 61)),
        new(DressingPalette.Flowers, seed + 88,
            [OnFertile, new PatchMask(flora.FlowerShare, flora.FlowerScale, seed + 33), new DrawMask(FlowersInAPatch, seed + 44)]),
        One(DressingPalette.DeadBush, OnDirt, new DrawMask(flora.DeadBushShare, seed + 71)),
        One(DressingPalette.Fern, OnFertile, new DrawMask(flora.FernShare, seed + 21)),
        One(DressingPalette.Grass, OnFertile),
    ];

    /// <summary>The plant of the first growth whose masks all hold, or null for bare ground.</summary>
    public static Plant? At(IReadOnlyList<PlantGrowth> growths, in MaskPosition position)
    {
        foreach (var growth in growths)
            if (Mask.AllHold(growth.Masks, in position)) return growth.Drawn(position.Sample);
        return null;
    }

    private Plant Drawn(Column sample) =>
        Plants[(int)(PatternNoise.Unit(sample.X, sample.Z, Draw) * Plants.Count) % Plants.Count];

    private static PlantGrowth One(Plant plant, params Mask[] masks) => new([plant], 0, masks);

    private static BlockMask Ground(params (int Id, int? Data)[] blocks) => new(blocks, Below: true);
}
