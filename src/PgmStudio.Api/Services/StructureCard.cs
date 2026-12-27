using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Render;
using PgmStudio.Render.Isometric;
using PgmStudio.Render.Eye;

namespace PgmStudio.Api.Services;

/// <summary>
/// The library's card for a block structure — a building, a tree or a boulder — drawn the way a pattern's is:
/// with the game's sprites where the studio has them, and in palette colours where it has not.
///
/// <para>A structure is seen as the volume it is, so the textured card is <see cref="StructurePicture"/>'s
/// three-quarter view of the structure on its patch of ground, embedded as an <c>&lt;img&gt;</c>. Without
/// sprites the card is the flat drawing the caller supplies. Either way it is drawn once per distinct input
/// (<see cref="Drawings"/>), and the textured name carries <see cref="PictureSprites.Identity"/> so a studio
/// that gains or changes its sprites draws again.</para>
/// </summary>
public static class StructureCard
{
    /// <summary>The pixels a library card's picture takes, and the multiple an editor's stage takes.</summary>
    public const int CardWide = 160, CardHigh = 120, StageScale = 2;

    /// <summary><paramref name="volume"/> as markup, at <paramref name="scale"/> times a card's size.</summary>
    public static string Stage(string drawer, string input, PictureSprites sprites,
        Func<(VoxelWorld World, BlockCuboid Box)> volume, int scale = StageScale)
        => Drawings.Svg($"{drawer}/{scale}/{sprites.Identity}", input,
            () => Markup(Drawn(sprites, volume(), scale), scale));

    /// <summary>A library row's card: <paramref name="volume"/> as a PNG, named before it is drawn.</summary>
    public static LibraryCard Card(string drawer, string input, PictureSprites sprites,
        Func<(VoxelWorld World, BlockCuboid Box)> volume)
        => new(Drawings.Name($"card/{drawer}/{sprites.Identity}", input), LibraryCard.Rendered,
            () => Drawn(sprites, volume(), 1));

    private static byte[] Drawn(PictureSprites sprites, (VoxelWorld World, BlockCuboid Box) volume, int scale)
        => sprites.Set is { } textures
            ? StructurePicture.Png(volume.World, volume.Box, textures, CardWide * scale, CardHigh * scale)
            : BoardIsometric.Isometric(volume.World, 0, IsometricPixels * scale, "", volume.Box)
              ?? throw new InvalidOperationException("the sample holds no block to draw");

    private const int IsometricPixels = 3;

    /// <summary>A rendered card as the markup the client shows, sized to the card it fills.</summary>
    public static string Markup(byte[] png, int scale = 1)
        => $"<img class=\"block-render\" alt=\"\" style=\"object-fit:contain\" width=\"{CardWide * scale}\" height=\"{CardHigh * scale}\" "
           + $"src=\"data:image/png;base64,{Convert.ToBase64String(png)}\">";
}
