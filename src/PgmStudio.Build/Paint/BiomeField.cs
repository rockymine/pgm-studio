using PgmStudio.Geom;
using System.Text.Json.Serialization;
using PgmStudio.Fields.Cells;
using PgmStudio.Fields.Noise;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>Which biome each chunk of the exported world carries, answered per column with numbers in blocks.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(SolidBiome), BiomeKinds.Solid)]
[JsonDerivedType(typeof(CellBiome), BiomeKinds.Cell)]
[JsonDerivedType(typeof(NoiseBiome), BiomeKinds.Noise)]
public abstract record BiomeField
{
    /// <summary>The biome the column at these <b>block</b> coordinates carries.</summary>
    public abstract byte At(int x, int z);

    /// <summary>The biome of a column.</summary>
    public byte At(Column column) => At(column.X, column.Z);
}

/// <summary>One biome over the whole map — what an unstated field is, and the plainest thing to say.</summary>
public sealed record SolidBiome(byte Id = Biome.Plains) : BiomeField
{
    public override byte At(int x, int z) => Id;
}

/// <summary>Jittered regions, each taking one biome from the list, sized in blocks.</summary>
public sealed record CellBiome(uint Seed, int CellSize, int Jitter, IReadOnlyList<byte> Palette) : BiomeField
{
    public override byte At(int x, int z)
    {
        if (Palette is not { Count: > 0 }) return Biome.Plains;
        var draw = new CellField(Seed, Math.Max(1, CellSize), Jitter, Warp: 0).Draw(x, 0, z);
        return Palette[(int)(draw % (uint)Palette.Count)];
    }

    public bool Equals(CellBiome? other) => other is not null
        && Seed == other.Seed && CellSize == other.CellSize && Jitter == other.Jitter
        && Palette.SequenceEqual(other.Palette);

    public override int GetHashCode() => HashCode.Combine(Seed, CellSize, Jitter, MaterialHash.Of(Palette));
}

/// <summary>
/// A fractal field cut into bands, one biome per band — regions that wander into one another rather than
/// meeting on a cell wall, which is what a coast of taiga into forest wants. <paramref name="Scale"/> is in
/// <b>blocks</b>, like a cell's size.
/// </summary>
public sealed record NoiseBiome(uint Seed, int Scale, int Octaves, IReadOnlyList<byte> Stops) : BiomeField
{
    public override byte At(int x, int z)
    {
        if (Stops is not { Count: > 0 }) return Biome.Plains;
        var v = new NoiseField(Seed, Scale, Octaves, PatternNoise.NoiseShape.Plain).At(x, 0, z);
        return Stops[Math.Clamp((int)(v * Stops.Count), 0, Stops.Count - 1)];
    }

    public bool Equals(NoiseBiome? other) => other is not null
        && Seed == other.Seed && Scale == other.Scale && Octaves == other.Octaves
        && Stops.SequenceEqual(other.Stops);

    public override int GetHashCode() => HashCode.Combine(Seed, Scale, Octaves, MaterialHash.Of(Stops));
}
