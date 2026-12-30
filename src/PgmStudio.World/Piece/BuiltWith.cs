using PgmStudio.Minecraft.Palette;

namespace PgmStudio.World;

/// <summary>Which materials a player builds with.</summary>
public static class BuiltWith
{
    /// <summary>Whether <paramref name="material"/> names a block a player builds with.</summary>
    public static bool Is(string material) => Blocks.FromMaterial(material) is { } block && Blocks.Is(block.Id, BlockTag.Buildable);
}
