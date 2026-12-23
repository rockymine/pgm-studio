using PgmStudio.Build.Houses;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>A house as a recipe: the one way a room's house and a building are laid.</summary>
public static class HouseRecipe
{
    /// <summary>Lays a house for a piece, turned by its placement, and answers its doorway blocks.</summary>
    /// <param name="world">The world to lay it in.</param>
    /// <param name="record">The build record.</param>
    /// <param name="piece">The piece that owns it, placed as <see cref="PlacementOf"/> says.</param>
    /// <param name="house">The house as stated.</param>
    /// <param name="carry">The frame that carries it from its stated place onto this image.</param>
    public static IReadOnlyList<LaidBlock> Place(VoxelWorld world, WorldProvenance record, Piece piece, StatedHouse house, Frame carry)
    {
        var (stamp, doorway) = HouseStamper.Stamp(house);
        Placer.Place(world, record, stamp.As(StampParts.House, carry.Then(piece.Placement.Frame.Inverse()), -house.FloorY), piece);
        return [.. doorway.Select(door => door.At(carry, _ => 0))];
    }

    /// <summary>Where an image of a house stands: over the middle of its walls, on its floor.</summary>
    public static Placement PlacementOf(StatedHouse house, Frame carry) =>
        new(new Frame(house.Plan.CarriedBy(carry).Bounds.Centre, carry.Turn), new Height.Absolute(house.FloorY));
}
