using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Image;
using PgmStudio.Vocabulary;

namespace PgmStudio.Render.Eye;

/// <summary>The square pictures a figure is drawn with, and the words over it.</summary>
internal static class NameText
{
    private const char Code = '\u00a7';

    private const int Pad = 2, Rows = 12;


    private const double BlocksAPixel = 0.0267;

    private const byte Shade = 64;

    /// <summary>A picture in the corner of a square, clear elsewhere, multiplied by <paramref name="tint"/>.</summary>
    public static BlockSprite Square(PngImage image, int? tint, BlockSprites sprites)
    {
        var size = Math.Max(image.Width, image.Height);
        var rgba = new byte[size * size * 4];
        for (var row = 0; row < image.Height; row++)
            Array.Copy(image.Rgba, row * image.Width * 4, rgba, row * size * 4, image.Width * 4);
        if (tint is { } rgb)
            for (var at = 0; at < rgba.Length; at += 4)
                for (var channel = 0; channel < 3; channel++)
                    rgba[at + channel] = (byte)(rgba[at + channel] * ((rgb >> (16 - channel * 8)) & 0xFF) / 255);
        return sprites.Own(new BlockSprite(size, rgba));
    }

    /// <summary>The words of a custom name on their shade, not yet placed; null without a font.</summary>
    public static NameLine? Of(string name, BlockTextureSet textures)
    {
        if (textures.Pictures.GetValueOrDefault("font/ascii") is not { Width: >= 128 } font) return null;
        var letters = Letters(name).ToList();
        var wide = letters.Sum(one => EntitySprites.Advance(font, one.Letter, one.Run.Bold)) + 2 * Pad;
        var size = Math.Max(wide, Rows);
        var rgba = new byte[size * size * 4];
        for (var row = 0; row < Rows; row++)
            for (var column = 0; column < wide; column++)
                rgba[(row * size + column) * 4 + 3] = Shade;
        var start = Pad;
        foreach (var (letter, run) in letters)
        {
            EntitySprites.Glyph(font, letter, run, (column, row, rgb) =>
            {
                var (across, down) = (start + column, Pad + row);
                if (across >= wide || down >= Rows) return;
                var at = (down * size + across) * 4;
                (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            });
            start += EntitySprites.Advance(font, letter, run.Bold);
        }
        return new NameLine(default, new BlockSprite(size, rgba), wide * BlocksAPixel, Rows * BlocksAPixel, ((double)wide / size, (double)Rows / size));
    }

    private static IEnumerable<(char Letter, SignRun Run)> Letters(string name)
    {
        var run = new SignRun("", "white", false, false);
        for (var at = 0; at < name.Length; at++)
        {
            if (name[at] != Code || at + 1 >= name.Length)
            {
                yield return (name[at], run);
                continue;
            }
            var code = name[++at];
            if (Uri.IsHexDigit(code)) run = run with { Color = ChatColorWords.All[Convert.ToInt32(code.ToString(), 16)] };
            else if (code == 'l') run = run with { Bold = true };
            else if (code == 'o') run = run with { Italic = true };
        }
    }
}
