using fNbt;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Image;
using PgmStudio.Vocabulary;

namespace PgmStudio.Render.Eye;

/// <summary>The sprites of signs, banners and heads, cut from a texture pack's pictures of things.</summary>
internal static class EntitySprites
{
    private const int SignTexels = 96;

    private const int LinePixels = 10, FirstLinePixels = 4, GlyphPixels = 8;

    private static readonly (string Face, int Left, int Top)[] HeadFaces =
        [("right", 0, 8), ("front", 8, 8), ("left", 16, 8), ("back", 24, 8), ("top", 8, 0), ("bottom", 16, 0)];

    private static readonly (int Type, string Kind, string Picture)[] Mobs =
    [
        (0, "skeleton", "skeleton/skeleton"), (1, "wither", "skeleton/wither_skeleton"), (2, "zombie", "zombie/zombie"),
        (TileReads.PlayerHead, "player", "steve"), (4, "creeper", "creeper/creeper"),
    ];

    /// <summary>The head a <c>SkullType</c> names, a player's for an unknown one.</summary>
    public static string HeadKind(int type) =>
        Mobs.FirstOrDefault(mob => mob.Type == type).Kind ?? "player";

    /// <summary>The sprites a block with nothing in it shows: plain wood, white cloth and the mobs' heads.</summary>
    public static IEnumerable<(string Name, BlockSprite Sprite)> Plain(IReadOnlyDictionary<string, PngImage> pictures)
    {
        if (pictures.GetValueOrDefault("sign") is { Width: >= 64, Height: >= 32 } sign)
        {
            var scale = sign.Width / 64;
            var board = Cut(sign, 28 * scale, 2 * scale, 24 * scale, 12 * scale, SignTexels);
            yield return ("sign_board", board);
            yield return ("sign_face", board);
            yield return ("sign_stick", Cut(sign, 2 * scale, 16 * scale, 2 * scale, 14 * scale, 16));
        }

        if (pictures.GetValueOrDefault("banner_base") is { Width: >= 64, Height: >= 64 } wood)
        {
            var scale = wood.Width / 64;
            yield return ("banner_pole", Cut(wood, 46 * scale, 2 * scale, 2 * scale, 42 * scale, 40));
            yield return ("banner_bar", Cut(wood, 2 * scale, 44 * scale, 20 * scale, 2 * scale, 40));
            foreach (var cloth in Cloth(pictures, WoolColors.DyeDamageOf("white"), []))
                yield return cloth;
        }

        foreach (var (_, kind, picture) in Mobs)
            if (pictures.GetValueOrDefault(picture) is { } image)
                foreach (var face in Head(image))
                    yield return ($"head_{kind}_{face.Face}", face.Sprite);
    }

    /// <summary>The sprites <paramref name="tile"/> makes of its block, by the names the block's shape asks for.</summary>
    /// <param name="id">The block's id.</param>
    /// <param name="tile">What the block holds.</param>
    /// <param name="textures">The pack the pictures and letters are read from.</param>
    public static IReadOnlyDictionary<string, BlockSprite> Of(int id, NbtCompound tile, BlockTextureSet textures)
    {
        var made = new Dictionary<string, BlockSprite>(StringComparer.Ordinal);
        if (id is Blocks.StandingSign or Blocks.WallSign)
        {
            if (Written(tile, textures) is { } face) made["sign_face"] = face;
        }
        else if (id is Blocks.StandingBanner or Blocks.WallBanner)
        {
            var patterns = tile.Get<NbtList>("Patterns")?.OfType<NbtCompound>().Select(pattern =>
                (pattern.Get<NbtString>("Pattern")?.Value ?? "", pattern.Get<NbtInt>("Color")?.Value ?? 0)).ToArray() ?? [];
            var dye = tile.Get<NbtInt>("Base")?.Value ?? WoolColors.DyeDamageOf("white");
            foreach (var (name, sprite) in Cloth(textures.Pictures, dye, patterns)) made[name] = sprite;
        }
        else if (id == Blocks.MobHead && TileReads.SkinHash(tile) is { } hash && textures.Skins.TryGetValue(hash, out var skin))
        {
            foreach (var face in Head(skin)) made[$"head_player_{face.Face}"] = face.Sprite;
        }
        return made;
    }

    private static IEnumerable<(string Face, BlockSprite Sprite)> Head(PngImage skin)
    {
        if (skin.Width < 64 || skin.Height < 32) yield break;
        var scale = skin.Width / 64;
        var hat = skin.Height >= skin.Width && !Opaque(skin, 32 * scale, 0, 32 * scale, 32 * scale);
        foreach (var (face, left, top) in HeadFaces)
        {
            var sprite = Cut(skin, left * scale, top * scale, 8 * scale, 8 * scale, 8 * scale);
            if (hat) Blend(sprite.Rgba, Cut(skin, (left + 32) * scale, top * scale, 8 * scale, 8 * scale, 8 * scale).Rgba);
            yield return (face, sprite);
        }
    }

    private static bool Opaque(PngImage picture, int left, int top, int wide, int high)
    {
        for (var row = top; row < top + high; row++)
            for (var column = left; column < left + wide; column++)
                if (picture.Rgba[(row * picture.Width + column) * 4 + 3] < 128) return false;
        return true;
    }

    private static void Blend(byte[] under, byte[] over)
    {
        for (var at = 0; at < under.Length; at += 4)
        {
            var weight = over[at + 3] / 255.0;
            for (var channel = 0; channel < 3; channel++)
                under[at + channel] = (byte)Math.Round(over[at + channel] * weight + under[at + channel] * (1 - weight));
            under[at + 3] = Math.Max(under[at + 3], over[at + 3]);
        }
    }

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

    private static BlockSprite Cut(PngImage picture, int left, int top, int wide, int high, int size)
    {
        var rgba = new byte[size * size * 4];
        for (var row = 0; row < size; row++)
            for (var column = 0; column < size; column++)
            {
                int across = left + column * wide / size, down = top + row * high / size;
                Array.Copy(picture.Rgba, (down * picture.Width + across) * 4, rgba, (row * size + column) * 4, 4);
            }
        return new BlockSprite(size, rgba);
    }

    private static IEnumerable<(string Name, BlockSprite Sprite)> Cloth(IReadOnlyDictionary<string, PngImage> pictures,
                                                                        int dye, (string Code, int Dye)[] patterns)
    {
        if (pictures.GetValueOrDefault("banner_base") is not { Width: >= 64, Height: >= 64 } wood) yield break;
        var painted = wood.Rgba.ToArray();
        Paint(painted, wood, pictures.GetValueOrDefault("banner/base"), dye);
        foreach (var (code, color) in patterns)
            if (BannerPatterns.All.FirstOrDefault(pattern => pattern.Code == code).Texture is { } texture)
                Paint(painted, wood, pictures.GetValueOrDefault($"banner/{texture}"), color);

        var cloth = wood with { Rgba = painted };
        var scale = wood.Width / 64;
        yield return ("banner_front", Cut(cloth, scale, scale, 20 * scale, 40 * scale, 40 * scale));
        yield return ("banner_back", Cut(cloth, 22 * scale, scale, 20 * scale, 40 * scale, 40 * scale));
    }

    private static void Paint(byte[] painted, PngImage wood, PngImage? mask, int dye)
    {
        if (mask is not { } layer || layer.Width != wood.Width || layer.Height != wood.Height) return;
        var rgb = Blocks.PackedRgb(Blocks.StainedGlass, Math.Clamp(WoolColors.DyeDamageOf("white") - dye, 0, 15));
        for (var at = 0; at < painted.Length; at += 4)
        {
            if (layer.Rgba[at + 3] == 0) continue;
            var weight = layer.Rgba[at] / 255.0;
            for (var channel = 0; channel < 3; channel++)
            {
                var dyed = wood.Rgba[at + channel] * (int)((rgb >> (16 - channel * 8)) & 0xFF) / 255;
                painted[at + channel] = (byte)Math.Round(dyed * weight + painted[at + channel] * (1 - weight));
            }
        }
    }

    private static BlockSprite? Written(NbtCompound tile, BlockTextureSet textures)
    {
        if (textures.Get("sign_board") is not { Size: SignTexels } board
            || textures.Pictures.GetValueOrDefault("font/ascii") is not { Width: >= 128 } font) return null;
        var lines = TileReads.SignLines(tile);
        if (lines.All(line => line.Count == 0)) return null;
        var rgba = board.Rgba.ToArray();
        for (var row = 0; row < lines.Count; row++)
        {
            var letters = lines[row].SelectMany(run => run.Text.Select(letter => (Letter: letter, Run: run))).ToList();
            var start = (SignTexels - letters.Sum(one => Advance(font, one.Letter, one.Run.Bold))) / 2;
            foreach (var (letter, run) in letters)
            {
                Stamp(rgba, font, letter, run, start, FirstLinePixels + row * LinePixels);
                start += Advance(font, letter, run.Bold);
            }
        }
        return new BlockSprite(SignTexels, rgba);
    }

    private static bool Inked(PngImage font, char letter, int column, int row)
    {
        var scale = font.Width / 128;
        int across = (letter % 16 * GlyphPixels + column) * scale, down = (letter / 16 * GlyphPixels + row) * scale;
        return font.Rgba[(down * font.Width + across) * 4 + 3] >= 128;
    }

    private static char Printed(char letter) => letter is >= ' ' and <= '~' ? letter : '?';

    internal static int Advance(PngImage font, char letter, bool bold)
    {
        var shown = Printed(letter);
        var wide = 2;
        for (var column = GlyphPixels - 1; column >= 0; column--)
            if (Enumerable.Range(0, GlyphPixels).Any(row => Inked(font, shown, column, row)))
            {
                wide = column + 1;
                break;
            }
        if (shown == ' ') wide = 3;
        return wide + 1 + (bold ? 1 : 0);
    }

    private static void Stamp(byte[] rgba, PngImage font, char letter, SignRun run, int left, int top) =>
        Glyph(font, letter, run, (column, row, rgb) => Ink(rgba, left + column, (top + row) * 2, rgb));

    /// <summary>Calls <paramref name="ink"/> for each pixel of a letter as <paramref name="run"/> writes it.</summary>
    internal static void Glyph(PngImage font, char letter, SignRun run, Action<int, int, uint> ink)
    {
        var rgb = (uint)(ChatColorWords.RgbOf(run.Color) ?? 0);
        var shown = Printed(letter);
        for (var row = 0; row < GlyphPixels; row++)
            for (var column = 0; column < GlyphPixels; column++)
            {
                if (!Inked(font, shown, column, row)) continue;
                var across = column + (run.Italic ? (GlyphPixels - 1 - row) / 4 : 0);
                for (var thick = 0; thick <= (run.Bold ? 1 : 0); thick++)
                    ink(across + thick, row, rgb);
            }
    }

    private static void Ink(byte[] rgba, int column, int row, uint rgb)
    {
        if (column < 0 || column >= SignTexels) return;
        for (var below = 0; below < 2; below++)
        {
            var at = ((row + below) * SignTexels + column) * 4;
            (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }
    }
}
