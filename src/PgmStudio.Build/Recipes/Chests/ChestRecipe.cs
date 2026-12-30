using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Intent;

namespace PgmStudio.Build.Recipes.Chests;

/// <summary>What every built chest is laid from, opening to the north, and the item stacks it holds.</summary>
public static class ChestRecipe
{
    /// <summary>One chest holding <paramref name="items"/>, as the part called <paramref name="part"/>.</summary>
    public static Stamp Chest(IReadOnlyList<ChestItem> items, string part = StampParts.Chest) =>
        new([new StampPart(part, [new LaidBlock(0, 0, 0, Blocks.Chest, BlockGeometry.Fronting(Side.North))], [BlockTiles.Chest(0, 0, 0, BlockTiles.Stacks(items))])]);

    /// <summary>A chest with its items, and the cleared air over it where its lid is asked for.</summary>
    public static Stamp Build(ChestSettings chest) =>
        chest.Lid ? new([.. Chest(chest.Items).Parts, StampPart.Of(StampParts.Lid, [(0, 1, 0)], Blocks.Air)]) : Chest(chest.Items, chest.OnGround ? StampParts.Foot : StampParts.Chest);
}
