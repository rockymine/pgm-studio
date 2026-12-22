using PgmStudio.Geom;
using PgmStudio.Build.Houses;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>
/// The wings a room's house is stamped from: the room's resolved frame as the first, wearing what the house's
/// first wing states, then the house's other wings. A joined wing reaching outside the room's region, or meeting
/// the rest in a joint a building cannot be made at (<see cref="WingJoints"/>), leaves the room standing alone
/// and says why.
/// </summary>
public static class RoomHouses
{
    /// <summary>The wings raised over a room's frame, and the findings that left the joined ones out.</summary>
    /// <param name="house">The house on its image; one wing answers none.</param>
    /// <param name="frame">The room's walls; a frame with none raises no building.</param>
    /// <param name="region">The rectangles the wings have to stay inside.</param>
    /// <param name="owner">The room the findings name.</param>
    /// <param name="turn">How the house is turned from the authored one.</param>
    public static (IReadOnlyList<Wing> Wings, IReadOnlyList<Finding> Refused) Of(
        RoomHouse? house, RoomFrame frame, IReadOnlyList<Rectangle> region, string owner, Turn turn = Turn.None)
    {
        if (house is not { Wings.Count: > 1 } || frame.Wall == 0) return ([], []);
        var wings = new List<Wing> { new(frame.MinX, frame.MinZ, frame.MaxX - 1, frame.MaxZ - 1, house.Wings[0].Spec) };
        foreach (var authored in house.Wings.Skip(1))
        {
            var cells = RoomHouse.RectOf(authored);
            wings.Add(new Wing((int)cells.MinX, (int)cells.MinZ, (int)cells.MaxX - 1, (int)cells.MaxZ - 1, authored.Spec));
        }

        var outside = wings.Skip(1).Select((wing, index) => (wing, index: index + 1))
            .FirstOrDefault(entry => !Inside(entry.wing, region));
        if (outside.index > 0)
            return ([], [new Finding(RoomFrameRules.FootprintOffPiece,
                $"wing {outside.index} of the house of '{owner}' reaches outside the region of its room, and the "
                + "room stands alone", Severity.Complaint, Field: "house.wings", Subjects: [owner])]);

        var plan = new BuildingPlan(wings).Settled(turn);
        var joints = WingJoints.Check(plan);
        return joints.Refuses
            ? ([], [.. joints.Refusals.Select(finding => finding with { Severity = Severity.Complaint, Subjects = [owner] })])
            : (plan.Wings, []);
    }

    private static bool Inside(Wing wing, IReadOnlyList<Rectangle> region)
    {
        for (var x = wing.MinX; x <= wing.MaxX; x++)
            for (var z = wing.MinZ; z <= wing.MaxZ; z++)
                if (!region.Any(rect => RegionSpan.HoldsBlock(rect, x, z)))
                    return false;
        return true;
    }
}
