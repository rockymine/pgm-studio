using PgmStudio.Build.Painting;

namespace PgmStudio.Build.Reading;

/// <summary>Reads the biome field a layout states.</summary>
public static class BiomeScope
{
    /// <summary>The field a layout states, or null where it states none and is plains everywhere.</summary>
    /// <param name="layoutJson">The layout document.</param>
    public static BiomeField? FieldOf(string layoutJson)
    {
        var biome = SketchLayout.Parse(layoutJson)?.Biome;
        return biome is null ? null : TerrainThemeJson.DeserializeBiome(biome.Value.GetRawText());
    }
}
