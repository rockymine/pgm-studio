using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Houses;

/// <summary>Cuts the doorways of a house and fills them as the style asks.</summary>
public static class DoorBuilder
{
    /// <summary>Cuts every doorway and answers the blocks filling them, a door leaf wherever one is one block wide.</summary>
    public static IReadOnlyList<LaidBlock> Lay(HouseDesign house, HouseBlocks blocks)
    {
        var filled = new List<LaidBlock>();
        var (head, chosen) = (house.Style.Doorway.Head, DoorMaterials.Of(house.Style.Doorway.Door));
        foreach (var door in house.Openings)
        {
            var fill = door.Width == 1 && !chosen.Opens ? DoorMaterials.Of(DoorMaterial.OakDoor) : chosen;
            var height = fill.Opens ? Math.Max(2, house.DoorHeight) : house.DoorHeight;
            var headed = head.Fits(door.Width, height);
            for (var course = 1; course <= height; course++)
                for (var step = 0; step < door.Width; step++)
                {
                    var (at, y) = (door.Wall[door.Lo + step], house.FloorY + course);
                    if (headed && course == height) blocks.Set(StampParts.Door, at, y, head.Piece(door.Wall.AlongX, step, door.Width));
                    else if (Filling(fill, door, step, course, house.Color) is { } block)
                    {
                        blocks.Set(StampParts.Door, at, y, block);
                        if (!block.IsAir) filled.Add(new LaidBlock(at.X, y, at.Z, block.Id, block.Data));
                    }
                }
        }
        return filled;
    }

    private static BlockState? Filling(DoorMaterials.DoorChoice fill, WallOpening door, int step, int course, int color)
    {
        var id = Blocks.IdOf(fill.Block);
        if (!fill.Opens) return new BlockState(id, fill.Coloured && color >= 0 ? color : 0);
        return course <= 2 ? new BlockState(id, Leaf(door, step, course)) : null;
    }

    private static int Leaf(WallOpening door, int step, int course)
    {
        var inward = door.Wall.Facing.Opposite();
        if (course == 1) return BlockGeometry.DoorLower(inward);
        var fromMiddle = 2 * step - (door.Width - 1);
        return BlockGeometry.DoorUpper(hingeRight: door.Wall.Facing.AlongRunsRight(reflected: false) ? fromMiddle < 0 : fromMiddle > 0);
    }
}
