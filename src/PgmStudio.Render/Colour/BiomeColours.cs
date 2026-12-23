using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Render.Colour;

/// <summary>The colour a block shows in the biome it stands in.</summary>
public static class BiomeColours
{
    /// <summary>The colour a block shows in a biome at a column, as <c>0xRRGGBB</c>.</summary>
    public static int PackedRgb(int id, int data, byte biome, int x, int z)
    {
        var channel = Blocks.TintOf(id, data);
        var stored = Blocks.PackedRgb(id, data);
        return channel == TintChannel.None ? stored : (int)BiomeTint.Rescale((uint)stored, biome, channel, x, z);
    }

    /// <summary>The colour of a block as a biome tints it, as <c>#rrggbb</c>.</summary>
    public static string Hex(int id, int data, byte biome, int x, int z) => $"#{PackedRgb(id, data, biome, x, z):x6}";
}
