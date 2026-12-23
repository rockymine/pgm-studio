using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Houses;

/// <summary>Where the doorways of a house are cut.</summary>
public static class HouseDoorways
{
    /// <summary>The given doors carried onto the walls, or one in the middle of the front.</summary>
    public static IReadOnlyList<WallOpening> Of(
        IReadOnlyList<RoomDoor>? doors, HouseStyle style, BuildingPlan body, WallSegment? front, bool reflected)
    {
        if (doors is not { Count: > 0 })
            return front is { } face && Fit(face, style.Doorway.CutWidth, TwiceMiddle(body, face.Facing), reflected) is { } own ? [own] : [];
        var carried = new List<WallOpening>();
        foreach (var door in doors)
            if (body.WallFacing(door.Edge, door.Lo + (door.Width - 1) / 2, door.Line) is { } wall
                && Fit(wall, door.Width, 2 * door.Lo + door.Width - 1, reflected) is { } fitted)
                carried.Add(fitted);
        return carried;
    }

    /// <summary>Twice the middle of a plan along one side, so a middle between two blocks is exact.</summary>
    public static int TwiceMiddle(BuildingPlan plan, Side side) => plan.Bounds.Along(side) is var run ? run.Min + run.Last : 0;

    /// <summary>The widest opening up to a width, as near a point of the wall as it allows; null for none.</summary>
    /// <param name="wall">The run it is cut through.</param>
    /// <param name="width">The width asked for.</param>
    /// <param name="centreTwice">Twice the place its middle is wanted at.</param>
    /// <param name="reflected">Whether the house is mirrored, which swaps its hands.</param>
    public static WallOpening? Fit(WallSegment wall, int width, int centreTwice, bool reflected)
    {
        var run = wall.Seat.IsEmpty ? wall.BetweenCorners : wall.Seat;
        var fitted = Math.Min(width, run.Length);
        if (fitted < 1) return null;
        var lowTwice = centreTwice - (fitted - 1);
        var start = (int)Math.Floor(lowTwice / 2.0);
        if (lowTwice % 2 != 0 && !wall.Facing.AlongRunsRight(reflected)) start++;
        return new WallOpening(wall, Math.Clamp(start, run.Min, run.Max - fitted), fitted);
    }
}
