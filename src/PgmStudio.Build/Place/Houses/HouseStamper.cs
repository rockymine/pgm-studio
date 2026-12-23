using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build.Houses;

/// <summary>A stamped house and its filled doorways.</summary>
/// <param name="Stamp">Its parts, where they stand in the world.</param>
/// <param name="Doorway">The blocks its doorways were filled with.</param>
public sealed record StampedHouse(Stamp Stamp, IReadOnlyList<LaidBlock> Doorway);

/// <summary>Settles a style on a plan and has the builder of each part lay its blocks, a later part over an earlier.</summary>
public static class HouseStamper
{
    /// <summary>The rectangle every block of a house over these walls lies in, its roof, beam ends and footing included.</summary>
    public static ColumnRect StampedExtent(ColumnRect walls, HouseStyle style) =>
        walls.Grown(Math.Max(Eaves(style), style.Beams.Any ? style.Beams.Reach : 0));

    /// <summary>The columns a house over these walls claims: the walls and the roof's overhang, its beam ends left out.</summary>
    public static ColumnRect StampedCells(ColumnRect walls, HouseStyle style) => walls.Grown(Eaves(style));

    /// <summary>Stamps the house of a room over its frame, or over its wings where it has some.</summary>
    public static StampedHouse Stamp(VoxelWorld world, RoomFrame frame, int floorY, HouseStyle style, int color = -1,
        IReadOnlyList<Wing>? wings = null, Turn turn = Turn.None, Fold? symmetry = null) =>
        Stamp(world, wings is { Count: > 0 } ? new BuildingPlan(wings) : new BuildingPlan(frame.Footprint), floorY, style, color, frame.Doors, turn, symmetry);

    /// <summary>Stamps a house over a plan, and nothing where the walls leave no room inside.</summary>
    /// <param name="world">The world the blocks are set in.</param>
    /// <param name="ground">The plan of the walls.</param>
    /// <param name="floorY">The course of the floor.</param>
    /// <param name="style">The style to build.</param>
    /// <param name="color">The dye of a team tinted material, -1 for none.</param>
    /// <param name="doors">The doors to cut; null cuts one in the front.</param>
    /// <param name="turn">The turn from the house the style describes.</param>
    /// <param name="symmetry">The symmetry of the board.</param>
    public static StampedHouse Stamp(VoxelWorld world, BuildingPlan ground, int floorY, HouseStyle style, int color = -1,
        IReadOnlyList<RoomDoor>? doors = null, Turn turn = Turn.None, Fold? symmetry = null)
    {
        if (ground.Walls.Count == ground.Cells.Count) return new StampedHouse(Stamping.Stamp.Of([]), []);
        var house = new HouseDesign(ground, floorY, style, color, doors, turn, symmetry);
        var blocks = new HouseBlocks(world, house);

        FoundationBuilder.Lay(house, blocks);
        FloorBuilder.Lay(house, blocks);
        RoofBuilder.Lay(house, blocks);
        WallBuilder.Lay(house, blocks);
        PostAndBeamBuilder.Lay(house, blocks);
        WindowBuilder.Lay(house, blocks);
        WayUpBuilder.Lay(house, blocks);
        GableBuilder.Lay(house, blocks);
        var doorway = DoorBuilder.Lay(house, blocks);
        PorchBuilder.Lay(house, blocks);
        return new StampedHouse(blocks.Stamp, doorway);
    }

    private static int Eaves(HouseStyle style) => Math.Max(1, style.Roof.Overhang);
}
