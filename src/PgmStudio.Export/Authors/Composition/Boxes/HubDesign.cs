using PgmStudio.Build.Composition;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>Draws the size and the form of a hub.</summary>
/// <param name="lane">How wide a lane is, in cells.</param>
/// <param name="cell">The blocks of a cell.</param>
/// <param name="rng">The draws of the board.</param>
public sealed class HubDesign(int lane, int cell, ComposeRng rng)
{
    private int LeastHole => LayoutCriteria.HoleWidth.Limits[0].LeastCells(cell);

    private int LeastRing => 2 * lane + LeastHole;

    private int LeastWide => 2 * lane + LeastRing;

    /// <summary>The box of a hub that covers about <paramref name="land"/> cells, along its front and away from it.</summary>
    public BoxSize Size(double land)
    {
        var aspect = rng.NextDouble(ComposerNumbers.HubAspect.Low!.Value, ComposerNumbers.HubAspect.High!.Value);
        var target = Math.Max(1, land);
        var leastDepth = ComposerNumbers.HubDepth.Lowest * lane;
        var leastAlong = lane + ComposerNumbers.HubPastLane.LeastCells(cell);
        var along = Math.Clamp((int)Math.Round(ColumnRect.SquareSide(target * aspect)), leastAlong, Math.Max(leastAlong, (int)(target / leastDepth)));
        return new(along, Math.Max(leastDepth, (int)Math.Round(target / along)));
    }

    /// <summary>The form of a hub <paramref name="width"/> by <paramref name="depth"/>, with its walls or arms.</summary>
    public HubFill Fill(int width, int depth)
    {
        var form = Form(width, depth);
        var walls = Walls(form, width, depth);
        return new(form, Walls: walls, Arms: form.Arms() > 0 ? Arms(width, form.Arms()) : null);
    }

    /// <summary>A form a box of this size has room for.</summary>
    public CompoundForm Form(int width, int depth)
    {
        if (width >= LeastWide && depth >= LeastRing)
            return rng.Pick(new[] { CompoundForm.P, CompoundForm.DoubleHole, CompoundForm.G, CompoundForm.Donut, CompoundForm.U });
        var offered = FillMenu.For(TeamRoles.Hub);
        if (width >= LeastRing && depth >= LeastRing)
            return rng.NextBool(ComposerNumbers.RingHub) ? CompoundForm.Donut : rng.Pick(offered.Where(form => form.Arms() > 0).ToList());
        return rng.Pick(offered.Where(form => form is CompoundForm.I || form.Arms() > 0).ToList());
    }

    /// <summary>The walls of a ring with one of them wider, or null where all four are one lane wide.</summary>
    public RingWalls? Walls(CompoundForm form, int width, int depth)
    {
        var ring = form switch
        {
            CompoundForm.Donut => width,
            CompoundForm.P or CompoundForm.DoubleHole or CompoundForm.G => width - 2 * lane,
            _ => 0,
        };
        if (ring <= 0 || !rng.NextBool(ComposerNumbers.WideWall)) return null;

        var taken = 2 * lane + Math.Max(lane, LeastHole);
        int across = ring - taken, deep = depth - taken;
        var wider = new List<WallRoom>();
        if (across > 0) wider.AddRange([new(Side.East, across), new(Side.West, across)]);
        if (deep > 0) wider.AddRange([new(Side.North, deep), new(Side.South, deep)]);
        if (wider.Count == 0) return null;

        var wall = rng.Pick(wider);
        var widened = lane + rng.NextInt(1, Math.Min(wall.Cells, lane) + 1);
        var even = RingWalls.Uniform(lane);
        return wall.Side switch
        {
            Side.North => even with { Top = widened },
            Side.East => even with { Right = widened },
            Side.South => even with { Bottom = widened },
            _ => even with { Left = widened },
        };
    }

    /// <summary>The stretch each arm takes on a spine <paramref name="spine"/> cells long, or null where they have no room.</summary>
    public IReadOnlyList<Span>? Arms(int spine, int arms)
    {
        var widest = WidestArm(lane);
        if (arms == 1)
        {
            var most = Math.Min(widest, spine - lane);
            return most < lane ? null : [new(0, rng.NextInt(lane, most + 1))];
        }
        if (arms != 2) return null;

        var leastBay = Math.Max(ComposerNumbers.HubBay.Lowest * lane, spine - 2 * widest);
        var mostBay = Math.Min(ComposerNumbers.HubBay.Highest * lane, spine - 2 * lane);
        if (leastBay > mostBay) return null;
        var bay = rng.NextInt(leastBay, mostBay + 1);
        int least = Math.Max(lane, spine - bay - widest), mostArm = Math.Min(widest, spine - bay - lane);
        if (least > mostArm) return null;
        var first = rng.NextInt(least, mostArm + 1);
        return [new(0, first), new(first + bay, spine)];
    }

    /// <summary>The arms of a hub none were drawn for, or null where they have no room.</summary>
    public static IReadOnlyList<Span>? PlainArms(int spine, int arms, int lane)
    {
        if (arms == 1) return spine < 2 * lane ? null : [new(0, lane)];
        if (arms != 2) return null;
        var bay = Math.Clamp(spine - 2 * lane, ComposerNumbers.HubBay.Lowest * lane, ComposerNumbers.HubBay.Highest * lane);
        var first = (spine - bay) / 2;
        return first < lane || spine - bay - first > WidestArm(lane) ? null : [new(0, first), new(first + bay, spine)];
    }

    private static int WidestArm(int lane) => (int)(ComposerNumbers.HubArm.High!.Value * lane);

    private readonly record struct WallRoom(Side Side, int Cells);
}
