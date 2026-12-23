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
    public static IReadOnlyList<(int X, int Y, int Z)> Place(VoxelWorld world, WorldProvenance record, PieceId piece,
        RoomFrame frame, int floorY, HouseStyle style, int color, IReadOnlyList<Wing> wings, Fold? symmetry = null)
    {
        var walls = wings.Count > 0
            ? (wings.Min(wing => wing.MinX), wings.Min(wing => wing.MinZ), wings.Max(wing => wing.MaxX), wings.Max(wing => wing.MaxZ))
            : (frame.MinX, frame.MinZ, frame.MaxX - 1, frame.MaxZ - 1);
        var window = HouseStamper.StampedExtent(walls, style);
        var (x, z) = new ColumnRect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ).Centre;
        var scratch = world.Window(window.MinX, window.MinZ, window.MaxX, window.MaxZ);
        var house = HouseStamper.Stamp(scratch, frame, floorY, style, color, wings, symmetry?.ImageTurn(piece.Image) ?? Turn.None, symmetry);
        var placement = new Placement(new Frame((x, z)), new Height.Absolute(floorY));
        Placer.Place(world, record, house.Stamp.As(StampParts.House, placement.Frame.Inverse(), -floorY), placement, piece);
        return house.Doorway;
    }
}
