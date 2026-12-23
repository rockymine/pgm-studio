using PgmStudio.Build.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Lays the form of a hub in its box, every wall of it reaching the sides.</summary>
public static class HubBoxEmitter
{
    /// <summary>The form of <paramref name="box"/>, counted from its corner, or null where <paramref name="refused"/> says why.</summary>
    public static Compound? Fill(Box box, out Findings refused)
    {
        refused = Findings.None;
        var hub = box.Hub ?? new HubFill(CompoundForm.I);
        int width = box.Rect.Width, depth = box.Rect.Depth, lane = box.LaneWidth;
        var walls = hub.Walls ?? RingWalls.Uniform(lane);
        var arms = hub.Arms ?? (hub.Form.Arms() > 0 ? HubDesign.PlainArms(width, hub.Form.Arms(), lane) : []);
        if (!FillMenu.For(TeamRoles.Hub).Contains(hub.Form))
        {
            refused = FillFindings.NotOffered(hub.Form, TeamRoles.Hub);
            return null;
        }
        if (arms is null)
        {
            refused = FillFindings.NotBuilt($"hub {width} cells wide has no room for the arms of the form {hub.Form.Word()} at a lane of {lane} cells");
            return null;
        }
        try
        {
            var compound = hub.Form switch
            {
                CompoundForm.L or CompoundForm.U => CompoundEmitter.SpineArms(width, lane, [.. arms.Select(arm => (arm.Min, arm.Length, depth - lane))]),
                CompoundForm.Donut => CompoundEmitter.Donut(walls, width, depth),
                CompoundForm.P => CompoundEmitter.P(walls, lane, width - 2 * lane, depth, 2 * lane),
                CompoundForm.DoubleHole => CompoundEmitter.DoubleHole(walls, lane, width - 2 * lane, depth, 2 * lane, depth, 0),
                CompoundForm.G => CompoundEmitter.G(walls, lane, width - 2 * lane, depth, width),
                _ => CompoundEmitter.Rectangle(width, depth),
            };
            return hub.FlipV ? compound.Turned(Turn.FlipZ, width, depth) : compound;
        }
        catch (ArgumentException reason)
        {
            refused = FillFindings.NotBuilt(reason.Message);
            return null;
        }
    }
}
