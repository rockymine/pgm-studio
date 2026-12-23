namespace PgmStudio.Minecraft.Palette;

public static partial class Blocks
{
    private const double BackShade = 0.42;

    /// <summary>The colour of a block as <c>0xRRGGBB</c>; an id outside the catalogue answers a steady colour of its own.</summary>
    public static int PackedRgb(int id, int data) => At(id, data) is { } block ? (int)block.Rgb : UnknownRgb(id, data);

    /// <summary>The biome colour a block takes.</summary>
    public static TintChannel TintOf(int id, int data) => At(id, data)?.Tint ?? TintChannel.None;

    /// <summary>The colour of a block as <c>#rrggbb</c>.</summary>
    public static string Hex(int id, int data) => At(id, data)?.Hex ?? ToHex(UnknownRgb(id, data));

    /// <summary>The colour of a block darkened with distance.</summary>
    /// <param name="depth">0 at the front of the view, 1 at its back.</param>
    public static string Hex(int id, int data, double depth)
    {
        var packed = PackedRgb(id, data);
        var keep = 1 - (1 - BackShade) * Math.Clamp(depth, 0, 1);
        return $"#{(int)((packed >> 16 & 0xFF) * keep):x2}{(int)((packed >> 8 & 0xFF) * keep):x2}{(int)((packed & 0xFF) * keep):x2}";
    }

    private static int UnknownRgb(int id, int data)
    {
        var hash = (uint)(id * 73856093 ^ data * 19349663) & 0xFFFFFFu;
        return (int)((hash >> 16 & 0xFF) % 220 << 16 | (hash >> 8 & 0xFF) % 220 << 8 | (hash & 0xFF) % 220);
    }

    private static string ToHex(int rgb) => $"#{rgb & 0xFFFFFF:x6}";
}
