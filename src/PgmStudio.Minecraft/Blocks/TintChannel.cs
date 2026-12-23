namespace PgmStudio.Minecraft.Palette;

/// <summary>Which colour of its biome a block takes.</summary>
public enum TintChannel
{
    /// <summary>The block has one colour in every biome.</summary>
    None,

    /// <summary>The biome's grass colour: the grass block, the short plants, sugar cane.</summary>
    Grass,

    /// <summary>The biome's foliage colour: leaves and vines.</summary>
    Foliage,

    /// <summary>The biome's water colour, which only swampland moves off white.</summary>
    Water,
}
