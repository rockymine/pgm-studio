namespace PgmStudio.Fields.Noise;

/// <summary>Layered noise, plain or bent.</summary>
/// <param name="Seed">What the noise is drawn from.</param>
/// <param name="Scale">Its width in blocks.</param>
/// <param name="Octaves">How many layers of finer detail are added.</param>
/// <param name="Shape">How each layer is bent.</param>
/// <param name="Rise">Its height, or 0 for one at every height.</param>
public readonly record struct NoiseField(uint Seed, int Scale, int Octaves, PatternNoise.NoiseShape Shape, int Rise = 0)
{
    /// <summary>The noise at a place, in [0, 1).</summary>
    public double At(int x, int y, int z) => PatternNoise.Field(x, y, z, Seed, Scale, Rise, Octaves, Shape);
}
