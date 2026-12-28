using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>A house as its author stated it.</summary>
/// <param name="Plan">The plan of its walls.</param>
/// <param name="FloorY">The course of its floor.</param>
/// <param name="Style">The form to build.</param>
/// <param name="Paint">The paint rules laid over it, or null for plain oak.</param>
/// <param name="Color">The dye of a team tinted material, -1 for none.</param>
/// <param name="Doors">The doors to cut; none cuts one in the front.</param>
public sealed record StatedHouse(BuildingPlan Plan, int FloorY, HouseStyle Style, IReadOnlyList<PaintRuleJson>? Paint = null, int Color = -1, IReadOnlyList<RoomDoor>? Doors = null)
{
    /// <summary>The frame of the middle column of its plan, unturned.</summary>
    public Frame Middle => new(Plan.Bounds.Centre);

    /// <summary>Where the image of it stands that <paramref name="carry"/> makes.</summary>
    public Placement PlacedBy(Frame carry = default) => new(Middle.Then(carry), new Height.Absolute(FloorY));

    /// <summary>The house of a room, read back from the image <paramref name="carry"/> made of it, over <paramref name="wings"/> or its frame.</summary>
    public static StatedHouse OfRoom(RoomFrame frame, IReadOnlyList<Wing> wings, int floorY, HouseStyle style, IReadOnlyList<PaintRuleJson>? paint, int color, Frame carry = default)
    {
        var back = carry.Inverse();
        var plan = wings.Count > 0 ? new BuildingPlan(wings) : new BuildingPlan(frame.Footprint);
        return new StatedHouse(plan.CarriedBy(back), floorY, style, paint, color, [.. frame.Doors.Select(door => door.CarriedBy(back))]);
    }
}
