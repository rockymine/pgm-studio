using PgmStudio.Build.Houses;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Stamping;

/// <summary>A house as a recipe: the one way a room's house and a building are laid.</summary>
public static class HouseRecipe
{
    /// <summary>Lays a house for a piece, which <see cref="PlacementOf"/> placed; <paramref name="carry"/> takes it from its stated place there.</summary>
    public static void Place(VoxelWorld world, WorldProvenance record, Piece piece, StatedHouse house, Frame carry) =>
        Placer.Place(world, record, HouseStamper.Stamp(house).As(StampParts.House, carry.Then(piece.Placement.Frame.Inverse()), -house.FloorY), piece);

    /// <summary>Where an image of a house stands: over the middle of its walls, on its floor.</summary>
    public static Placement PlacementOf(StatedHouse house, Frame carry) =>
        new(new Frame(house.Plan.CarriedBy(carry).Bounds.Centre, carry.Turn), new Height.Absolute(house.FloorY));
}
