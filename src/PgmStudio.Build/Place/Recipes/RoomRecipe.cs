using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds a wool room or a spawn: the foundation it stands on and the house round it.</summary>
public static class RoomRecipe
{
    /// <summary>The room round the middle column of its plan, its floor on course 0.</summary>
    public static Stamp Build(RoomSettings room) => new(
    [
        StampPart.Of(StampParts.Foundation, room.Foundation ?? [], Blocks.Stone),
        .. room.House is { } house ? HouseRecipe.Build(house).Parts : [],
    ]);
}
