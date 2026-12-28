namespace PgmStudio.Minecraft.Palette;

/// <summary>What one block shows on one face: the sprite it wears there, and what that sprite reads as.
///
/// <para><see cref="Texture"/> is the 1.8 sprite's own name, and it is the field that answers a question no
/// colour can: two blocks naming the same sprite are the same block on that face. Sandstone, smooth
/// sandstone and the double sandstone slab all wear <c>sandstone_top</c>, so a surface pattern built from
/// two of them has one block in it whatever the document says — while a wall pattern from the same two has
/// two, because their sides differ.</para>
///
/// <para><see cref="Contrast"/> is the standard deviation of luma over the sprite's opaque pixels: the axis
/// a mean colour cannot carry. Stone and cobblestone are four counts apart per channel and differ by a
/// factor of 2.5 here. <see cref="Colours"/> counts distinct RGB values in the sprite's 256 — five means a
/// hand-picked ramp, two hundred a generated field.</para></summary>
/// <param name="Texture">The 1.8 sprite this face wears.</param>
/// <param name="Contrast">Spread of luma over the opaque pixels.</param>
/// <param name="Colours">Distinct RGB values in the sprite.</param>
/// <param name="Construction">How the sprite is drawn — see <see cref="BlockLook.Flags"/>.</param>
public readonly record struct FaceLook(string Texture, double Contrast, int Colours,
                                       IReadOnlyList<string> Construction);

/// <summary>How the sprites of a block look on its top and its side: how much they vary and how they are built.</summary>
public static class BlockLook
{
    /// <summary>The words <see cref="FaceLook.Construction"/> is drawn from, each with what it means. They
    /// are not exclusive — stone brick is <c>masonry</c> and <c>bevelled</c>, and saying both is more use
    /// than choosing one.</summary>
    public static readonly IReadOnlyDictionary<string, string> Flags = new Dictionary<string, string>
    {
        ["inlaid"] = "another sprite with a material painted into it — every stone ore is stone with its own",
        ["masonry"] = "straight mortar lines: rows or columns running flat and stepping away from their neighbours",
        ["tiled"] = "the sprite repeats at a period of 2, 4 or 8",
        ["panelled"] = "few distinct rows or columns — regular structure with no clean period",
        ["bevelled"] = "a chamfered edge: one border lit, another shaded",
        ["dithered"] = "150 or more distinct colours in 256 pixels — a generated field",
        ["ramped"] = "twelve colours or fewer — drawn from a small hand-picked set",
        ["grained-x"] = "runs visibly across",
        ["grained-y"] = "runs visibly down",
        ["flat"] = "contrast under 8",
    };

    /// <summary>The look from above, or null for a block without a measured look.</summary>
    public static FaceLook? Top(int id, int data) => Of(id, data)?.Top;

    /// <summary>How it reads from the side.</summary>
    public static FaceLook? Side(int id, int data) => Of(id, data)?.Side;

    private static (FaceLook Top, FaceLook Side)? Of(int id, int data)
    {
        if (BlockLookData.ByBlock.TryGetValue((id << 4) | (data & 0xF), out var exact))
            return (Face(exact.Top), Face(exact.Side));
        return null;
    }

    private static FaceLook Face(BlockLookData.Face f) => new(f.Texture, f.Contrast, f.Colours, f.Construction);
}
