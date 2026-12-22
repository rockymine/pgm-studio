namespace PgmStudio.Geom;

/// <summary>A side of a block shape and the way a wall on it faces, in Bukkit's compass: <see cref="North"/>
/// is the low-z side, <see cref="West"/> the low-x side. A room's wall, a door's edge, the edge a shape docks
/// and the way a prop looks are all this.</summary>
public enum Side { North, South, West, East }

/// <summary>What a <see cref="Side"/> is: its outward step, the axis a wall on it runs along, its opposite, and
/// where a <see cref="Turn"/> carries it.</summary>
public static class Sides
{
    /// <summary>The four sides in the reading order an author meets them, which breaks a tie nothing else
    /// settles.</summary>
    public static readonly Side[] All = [Side.North, Side.South, Side.West, Side.East];

    /// <summary>The step from a column on this side of a shape to the column outside it.</summary>
    public static (int X, int Z) Outward(this Side side) => side switch
    {
        Side.North => (0, -1),
        Side.South => (0, 1),
        Side.West => (-1, 0),
        _ => (1, 0),
    };

    /// <summary>The step from a wall on this side to the column behind it, into the shape.</summary>
    public static (int X, int Z) Inward(this Side side)
    {
        var (x, z) = side.Outward();
        return (-x, -z);
    }

    /// <summary>The side a step points along, or null for a step that is not one of the four.</summary>
    public static Side? OfStep(int dx, int dz) => (dx, dz) switch
    {
        (0, < 0) => Side.North,
        (0, > 0) => Side.South,
        (< 0, 0) => Side.West,
        (> 0, 0) => Side.East,
        _ => null,
    };

    /// <summary>The side across the shape from this one.</summary>
    public static Side Opposite(this Side side) => side switch
    {
        Side.North => Side.South,
        Side.South => Side.North,
        Side.West => Side.East,
        _ => Side.West,
    };

    /// <summary>Whether a wall on this side runs along x, so the line it stands on is a z. A wall facing north
    /// or south runs east to west.</summary>
    public static bool AlongX(this Side side) => side is Side.North or Side.South;

    /// <summary>Whether the side is the high end of its axis: the wall standing on a shape's max line.</summary>
    public static bool Positive(this Side side) => side is Side.South or Side.East;

    /// <summary>How far a direction leans into a wall on this side: the dot product of the step with the
    /// wall's outward face.</summary>
    public static int Lean(this Side side, (int Dx, int Dz) direction)
    {
        var (ox, oz) = side.Outward();
        return direction.Dx * ox + direction.Dz * oz;
    }

    /// <summary>The side one point lies on seen from another, east or west on a tie.</summary>
    public static Side Toward((double X, double Z) from, (double X, double Z) to)
    {
        var (dx, dz) = (to.X - from.X, to.Z - from.Z);
        return Math.Abs(dx) >= Math.Abs(dz) ? dx >= 0 ? Side.East : Side.West : dz >= 0 ? Side.South : Side.North;
    }

    /// <summary>The side a direction leans into most, out of the ones offered, the first of them on a tie;
    /// null where none is offered.</summary>
    public static Side? Nearest((int Dx, int Dz) direction, IReadOnlyList<Side> sides)
    {
        Side? best = null;
        var bestLean = int.MinValue;
        foreach (var side in sides)
        {
            var lean = side.Lean(direction);
            if (lean <= bestLean) continue;
            (best, bestLean) = (side, lean);
        }
        return best;
    }

    /// <summary>Whether a step up the along axis of a wall on this side runs toward the right hand of someone
    /// inside looking out through it. A <paramref name="reflected"/> shape is a mirror image, whose hands are
    /// swapped.</summary>
    public static bool AlongRunsRight(this Side side, bool reflected) =>
        (side is Side.North or Side.East) != reflected;

    /// <summary>The low end of a <paramref name="width"/>-wide stretch of the run <paramref name="lo"/> to
    /// <paramref name="hi"/> inclusive whose low end counted from the left hand (<see cref="AlongRunsRight"/>)
    /// is <paramref name="fromLeft"/>. With <paramref name="width"/> 1 it is its own inverse.</summary>
    public static int Handed(this Side side, bool reflected, int lo, int hi, int fromLeft, int width = 1) =>
        side.AlongRunsRight(reflected) ? fromLeft : lo + hi - (fromLeft + width - 1);

    /// <summary>The side this one becomes under <paramref name="turn"/>.</summary>
    public static Side Turned(this Side side, Turn turn)
    {
        var (x, z) = side.Outward();
        var (dx, dz) = turn.Direction(x, z);
        return OfStep(dx, dz) ?? side;
    }

    /// <summary>The turn that lays a shape's north side onto <paramref name="side"/>: the identity, a flip, or a
    /// quarter turn.</summary>
    public static Turn NorthOnto(this Side side) => side switch
    {
        Side.North => Turn.None,
        Side.South => Turn.FlipZ,
        Side.East => Turn.Clockwise,
        _ => Turn.Anticlockwise,
    };
}
