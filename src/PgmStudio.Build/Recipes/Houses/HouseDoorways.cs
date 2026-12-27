using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Where the doorways of a house are cut.</summary>
public static class HouseDoorways
{
    /// <summary>The least courses of a doorway no room states.</summary>
    public const int LeastHeight = 3;

    /// <summary>The given doors carried onto the walls, or one in the middle of the front.</summary>
    public static IReadOnlyList<WallOpening> Of(
        IReadOnlyList<RoomDoor>? doors, HouseStyle style, BuildingPlan body, WallSegment? front)
    {
        if (doors is not { Count: > 0 })
            return front is { } face && Fit(face, style.Doorway.CutWidth, TwiceMiddle(body, face.Facing)) is { } own ? [own] : [];
        var carried = new List<WallOpening>();
        foreach (var door in doors)
            if (body.WallFacing(door.Edge, door.Lo + (door.Width - 1) / 2, door.Line) is { } wall
                && Fit(wall, door.Width, 2 * door.Lo + door.Width - 1) is { } fitted)
                carried.Add(fitted);
        return carried;
    }

    /// <summary>Twice the middle of a plan along one side, so a middle between two blocks is exact.</summary>
    public static int TwiceMiddle(BuildingPlan plan, Side side) => plan.Bounds.Along(side) is var run ? run.Min + run.Last : 0;

    /// <summary>The widest opening up to a width, as near a point of the wall as it allows; null for none.</summary>
    /// <param name="wall">The run it is cut through.</param>
    /// <param name="width">The width asked for.</param>
    /// <param name="centreTwice">Twice the place its middle is wanted at.</param>
    public static WallOpening? Fit(WallSegment wall, int width, int centreTwice)
    {
        var run = wall.Seat.IsEmpty ? wall.BetweenCorners : wall.Seat;
        var fitted = Math.Min(width, run.Length);
        if (fitted < 1) return null;
        var lowTwice = centreTwice - (fitted - 1);
        var start = (int)Math.Floor(lowTwice / 2.0);
        if (lowTwice % 2 != 0 && !wall.Facing.AlongRunsRight(reflected: false)) start++;
        return new WallOpening(wall, Math.Clamp(start, run.Min, run.Max - fitted), fitted);
    }
}
