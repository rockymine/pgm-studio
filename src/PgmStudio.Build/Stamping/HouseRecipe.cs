using PgmStudio.Build.Houses;
using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>A room's house as a recipe: what <see cref="HouseStamper"/> builds over a frame, laid by the placer.</summary>
public static class HouseRecipe
{
    /// <summary>The part name of a room's house.</summary>
    public const string HousePart = "house";

    /// <summary>Builds the house over <paramref name="frame"/>, lays it for <paramref name="thing"/> and answers its filled doorway blocks.</summary>
    public static IReadOnlyList<(int X, int Y, int Z)> Place(VoxelWorld world, WorldProvenance? record, StampId? thing,
        RoomFrame frame, int floorY, HouseStyle style, int color, IReadOnlyList<Wing> wings)
    {
        var walls = wings.Count > 0
            ? (wings.Min(wing => wing.MinX), wings.Min(wing => wing.MinZ), wings.Max(wing => wing.MaxX), wings.Max(wing => wing.MaxZ))
            : (frame.MinX, frame.MinZ, frame.MaxX - 1, frame.MaxZ - 1);
        var window = HouseStamper.StampedExtent(walls, style);
        var (x, z) = new ColumnRect(frame.MinX, frame.MinZ, frame.MaxX, frame.MaxZ).Centre;
        var (stamp, doors) = Stamp.Recorded(world, window, (x, floorY, z), HousePart,
            scratch => HouseStamper.Stamp(scratch, frame, floorY, style, color, wings));
        Placer.Place(world, record, stamp, new Placement(thing, ProvenancePass.Structure, x, z, new Height.Absolute(floorY)));
        return doors;
    }
}
