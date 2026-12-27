using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>Stamps a house and lays it into a world where its plan stands.</summary>
internal static class LaidHouse
{
    public static Stamp Into(VoxelWorld world, RoomFrame frame, int floorY, HouseStyle style, int color = -1) =>
        Into(world, new BuildingPlan(frame.Footprint), floorY, style, color, frame.Doors);

    public static Stamp Into(VoxelWorld world, BuildingPlan plan, int floorY, HouseStyle style, int color = -1,
        IReadOnlyList<RoomDoor>? doors = null)
    {
        var house = HouseStamper.Stamp(new StatedHouse(plan, floorY, style, color, doors));
        Placer.Lay(world, new WorldProvenance(), house, new Placement(default, new Height.Absolute(0)), new PieceId(PieceKinds.House, "house", 0));
        return house;
    }
}
