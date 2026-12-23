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
    /// <summary>Lays the house of <paramref name="piece"/>, as authored and turned by its placement, and answers its doorway blocks.</summary>
    public static IReadOnlyList<LaidBlock> Place(VoxelWorld world, WorldProvenance record, PieceId piece,
        RoomFrame frame, int floorY, HouseStyle style, int color, IReadOnlyList<Wing> wings, Frame carry = default)
    {
        var authored = carry.Inverse();
        var plan = (wings.Count > 0 ? new BuildingPlan(wings) : new BuildingPlan(frame.Footprint)).CarriedBy(authored);
        var scratch = new VoxelWorld();
        var house = HouseStamper.Stamp(scratch, plan, floorY, style, color, [.. frame.Doors.Select(door => door.CarriedBy(authored))]);
        var placement = new Placement(new Frame(frame.Footprint.Centre, carry.Turn), new Height.Absolute(floorY));
        Placer.Place(world, record, house.Stamp.As(StampParts.House, carry.Then(placement.Frame.Inverse()), -floorY), placement, piece);
        return [.. house.Doorway.Select(door => door.At(carry, _ => 0))];
    }
}
