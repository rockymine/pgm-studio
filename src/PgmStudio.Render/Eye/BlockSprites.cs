using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Render.Colour;

namespace PgmStudio.Render.Eye;

/// <summary>
/// The sprite a block shows on a face, tinted the way the game tints it — every picture drawn with the game's
/// own textures reads its sprites here. Each sprite is tinted once per colour, and in flat mode reduced to its
/// mean. Not safe to share across threads; a picture holds its own.
/// </summary>
public sealed class BlockSprites(BlockTextureSet textures, bool flat = false)
{
    private const uint Untinted = 0xFFFFFF;

    /// <summary>The colour a block's tinted sides take at a place in a biome.</summary>
    public static uint Tint(int id, int data, byte biome, int x, int z)
    {
        if (Blocks.FixedTint(id, data) is { } own) return own;
        var channel = Blocks.TintOf(id, data);
        return channel == TintChannel.None ? Untinted : BiomeTint.Of(biome, channel, x, z);
    }

    /// <summary>The sprite a block shows from above or from the side, or null.</summary>
    public BlockSprite? Face(int id, int data, bool top, byte biome, int x, int z)
    {
        var quads = Quads(id, data);
        if (quads is null) return null;
        var toward = top ? new Vec3(0, 1, 0) : new Vec3(0, 0, 1);
        var facing = quads.Where(quad => quad.Normal.Dot(toward) > 0.99).ToList();
        if (facing.Count == 0) facing = [.. quads.Take(1)];
        var tint = Tint(id, data, biome, x, z);
        BlockSprite? laid = null;
        foreach (var quad in facing)
        {
            if (Get(quad.Texture, quad.Tinted ? tint : Untinted) is not { } sprite) continue;
            laid = laid is null ? sprite : Lay(laid, sprite);
        }
        return laid;
    }

    /// <summary>The rectangles a block is drawn with, or null for an unknown one.</summary>
    /// <param name="id">The block's id.</param>
    /// <param name="data">Its data.</param>
    /// <param name="around">What its neighbours decide, or null.</param>
    /// <param name="head">A skull's kind and floor rotation, or null.</param>
    public IReadOnlyList<ModelQuad>? Quads(int id, int data, IReadOnlyDictionary<string, string>? around = null,
                                           (int Kind, int Rotation)? head = null)
    {
        if (HandModels.Of(id, data, around, head) is { } elements) return [.. elements.SelectMany(element => element.Quads())];
        return BlockStates.Of(id, data, around) is { } state ? textures.Models.Find(state) : null;
    }

    /// <summary>A sprite of one block's own, in the mean colour where the sprites are flat.</summary>
    public BlockSprite Own(BlockSprite made) => flat ? new BlockSprite(made.Size, Mean(made.Rgba)) : made;

    private readonly Dictionary<(string Name, uint Tint), BlockSprite?> _made = [];

    public BlockSprite? Get(string name, uint tint)
    {
        if (_made.TryGetValue((name, tint), out var made)) return made;
        BlockSprite? sprite = null;
        if (textures.Get(name) is { } source)
        {
            var rgba = Tinted(source.Rgba, tint);
            sprite = new BlockSprite(source.Size, flat ? Mean(rgba) : rgba);
        }
        return _made[(name, tint)] = sprite;
    }

    public BlockSprite Solid(uint rgb) => new(1, [(byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255]);

    private static byte[] Tinted(byte[] rgba, uint tint)
    {
        var copy = (byte[])rgba.Clone();
        if (tint == Untinted) return copy;
        int red = (int)(tint >> 16) & 0xFF, green = (int)(tint >> 8) & 0xFF, blue = (int)tint & 0xFF;
        for (var i = 0; i < copy.Length; i += 4)
        {
            copy[i] = (byte)(copy[i] * red / 255);
            copy[i + 1] = (byte)(copy[i + 1] * green / 255);
            copy[i + 2] = (byte)(copy[i + 2] * blue / 255);
        }
        return copy;
    }

    private static BlockSprite Lay(BlockSprite under, BlockSprite over)
    {
        if (under.Size != over.Size) return under;
        var laid = (byte[])under.Rgba.Clone();
        for (var i = 0; i < laid.Length; i += 4)
        {
            var weight = over.Rgba[i + 3] / 255.0;
            for (var channel = 0; channel < 3; channel++)
                laid[i + channel] = (byte)(laid[i + channel] * (1 - weight) + over.Rgba[i + channel] * weight);
        }
        return new BlockSprite(under.Size, laid);
    }

    /// <summary>Every opaque texel replaced by the mean of the opaque ones; transparency is kept, so a leaf
    /// still lets the ray through where it did.</summary>
    private static byte[] Mean(byte[] rgba)
    {
        long red = 0, green = 0, blue = 0, count = 0;
        for (var i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] == 0) continue;
            red += rgba[i]; green += rgba[i + 1]; blue += rgba[i + 2]; count++;
        }
        if (count == 0) return rgba;
        var flatRgba = (byte[])rgba.Clone();
        for (var i = 0; i < flatRgba.Length; i += 4)
        {
            if (flatRgba[i + 3] == 0) continue;
            flatRgba[i] = (byte)(red / count); flatRgba[i + 1] = (byte)(green / count); flatRgba[i + 2] = (byte)(blue / count);
        }
        return flatRgba;
    }
}
