using PgmStudio.Build.Houses;
using PgmStudio.Intent;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Stamping;

/// <summary>A room's house as a recipe: what <see cref="HouseStamper"/> builds over a frame, laid by the placer.</summary>
public static class HouseRecipe
{

    /// <summary>Lays the house of <paramref name="piece"/>, turned as its image is, and answers its filled doorway blocks.</summary>
    public static IReadOnlyList<LaidBlock> Place(VoxelWorld world, WorldProvenance record, PieceId piece,
        RoomFrame frame, int floorY, HouseStyle style, int color, IReadOnlyList<Wing> wings, Fold? symmetry = null)
    {
        var walls = wings.Select(wing => wing.Rect).DefaultIfEmpty(frame.Footprint).Aggregate((all, wing) => all.Around(wing));
        var window = HouseStamper.StampedExtent(walls, style);
        var scratch = world.Window(window.MinX, window.MinZ, window.LastX, window.LastZ);
        var house = HouseStamper.Stamp(scratch, frame, floorY, style, color, wings, symmetry?.ImageTurn(piece.Image) ?? Turn.None, symmetry);
        var placement = new Placement(new Frame(frame.Footprint.Centre), new Height.Absolute(floorY));
        Placer.Place(world, record, house.Stamp.As(StampParts.House, placement.Frame.Inverse(), -floorY), placement, piece);
        return house.Doorway;
    }
}
