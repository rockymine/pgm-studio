using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Fields.Cells;
using PgmStudio.Fields.Grids;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Masks;

/// <summary>Reads a mask as stated into one that can be asked.</summary>
public static class MaskReader
{
    /// <summary>The blocks a name stands for, both still and flowing for water and lava.</summary>
    /// <returns>Empty where no block has the name.</returns>
    public static IReadOnlyList<(int Id, int? Data)> BlocksNamed(string? name) =>
        name?.Trim().ToLowerInvariant() is BlockGroups.Water or BlockGroups.Lava ? BlockGroups.Named(name.Trim().ToLowerInvariant())!.Blocks
        : name is not null && Blocks.Named(name) is { } block ? [(block.Id, Blocks.HasKinds(block.Id) && block.Data >= 0 ? block.Data : null)] : [];

    /// <summary>The masks of the rule or line <paramref name="owner"/>, those of an unknown kind left out.</summary>
    public static IEnumerable<Mask> MasksOf(IReadOnlyList<MaskJson?>? masks, string? owner) =>
        (masks ?? []).Select((mask, index) => mask is null ? null : MaskOf(mask, owner ?? "", index)).OfType<Mask>();

    /// <summary>One mask as stated, or null for a kind there is none of.</summary>
    /// <param name="mask">The stated mask.</param>
    /// <param name="owner">The id of the rule or line that states it.</param>
    /// <param name="index">Its place in the list.</param>
    public static Mask? MaskOf(MaskJson mask, string owner, int index)
    {
        var (seed, cellSize, scale, octaves, rise) = (mask.Seed ?? SeedOf(owner, index), Math.Max(1, mask.CellSize ?? 1), Math.Max(1, mask.Scale ?? 1), mask.Octaves ?? 2, mask.Rise ?? 0);
        FieldMask Noise(PatternNoise.NoiseShape shape) => new(new NoiseField(seed, scale, octaves, shape, rise).At, mask.From, mask.To);
        int? from = mask.From is { } least ? (int)Math.Ceiling(least) : null, to = mask.To is { } most ? (int)Math.Floor(most) : null;
        switch (mask.Kind)
        {
            case MaskKinds.Depth: return new DepthMask(from, to);
            case MaskKinds.Height: return new HeightMask(from, to);
            case MaskKinds.Slope: return new SlopeMask(from, to);
            case MaskKinds.Blocks:
                var toward = CompassStep(mask.Side);
                var sought = new BlockMask([.. (mask.Blocks ?? []).SelectMany(BlocksNamed), .. (mask.Groups ?? []).SelectMany(group => BlockGroups.Named(group)?.Blocks ?? [])],
                    mask.Of, toward is null ? mask.Side ?? MaskSides.At : MaskSides.At, mask.Within ?? 1, mask.Not, mask.Parts);
                return toward is { } step ? new BesideMask(step, sought) : sought;
            case MaskKinds.Cell: return new FieldMask(new CellField(seed, cellSize, mask.Jitter ?? (mask.CellSize is null ? 0 : 100), mask.Warp ?? 0, rise).At, mask.From, mask.To);
            case MaskKinds.Voronoi: return new FieldMask(new VoronoiField(seed, cellSize, rise).At, mask.From, mask.To);
            case MaskKinds.Checker: return new FieldMask(new CheckerField(cellSize).At, mask.From, mask.To);
            case MaskKinds.Stripes: return new FieldMask(new StripesField(cellSize, mask.Angle ?? 0).At, mask.From, mask.To);
            case MaskKinds.Noise: return Noise(PatternNoise.NoiseShape.Plain);
            case MaskKinds.Turbulence: return Noise(PatternNoise.NoiseShape.Billow);
            case MaskKinds.Electric: return Noise(PatternNoise.NoiseShape.Ridge);
            default: return null;
        }
    }

    private static BlockStep? CompassStep(string? side)
    {
        Side? toward = side switch
        {
            MaskSides.North => Side.North,
            MaskSides.East => Side.East,
            MaskSides.South => Side.South,
            MaskSides.West => Side.West,
            _ => null,
        };
        return toward?.Outward() is var (x, z) ? new BlockStep(x, 0, z) : null;
    }

    private static uint SeedOf(string owner, int index)
    {
        var seed = (uint)index;
        foreach (var letter in owner) seed = PatternNoise.Hash(letter, index, seed);
        return seed;
    }
}
