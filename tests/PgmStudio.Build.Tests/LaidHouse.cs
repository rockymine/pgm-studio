using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Masks;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>Stamps a house, lays it into a world where its plan stands, and lays its paint.</summary>
internal static class LaidHouse
{
    public static Stamp Into(VoxelWorld world, RoomFrame frame, int floorY, HouseStyle style, int color = -1) =>
        Into(world, new BuildingPlan(frame.Footprint), floorY, style, color, frame.Doors);

    public static Stamp Into(VoxelWorld world, BuildingPlan plan, int floorY, HouseStyle style, int color = -1,
        IReadOnlyList<RoomDoor>? doors = null)
    {
        Laid(world, new StatedHouse(plan, floorY, style, color, doors));
        return HouseStamper.Stamp(new StatedHouse(plan, floorY, style, color, doors));
    }

    public static WorldProvenance Record(BuildingPlan plan, int floorY, HouseStyle style) => Laid(new VoxelWorld(), new StatedHouse(plan, floorY, style));

    private static WorldProvenance Laid(VoxelWorld world, StatedHouse stated)
    {
        var record = new WorldProvenance();
        var placed = new Piece(new PieceId(PieceKinds.House, "house", 0), stated.PlacedBy());
        Placer.Place(world, record, HouseRecipe.Build(stated), placed.Placement, placed.Id);
        PiecePaint.LayStyle(world, record, new MaskSurroundings(world, (x, z) => (x, z), PlacesOf: (id, parts) => PiecePlaces.Of(record, [], null, id, parts)), placed, stated);
        return record;
    }
}
