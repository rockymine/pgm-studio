using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Intent;

namespace PgmStudio.Build.Houses;

/// <summary>Where a column stands in a <see cref="BuildingPlan"/>.</summary>
/// <param name="Ring">Steps in from the nearest wall, -1 off the plan.</param>
/// <param name="Arc">The place round the outline, clockwise, -1 off the wall.</param>
/// <param name="Turn">How sharply the outline bends there, in degrees.</param>
/// <param name="Run">The axis the wall runs along (<see cref="GridBoundary.RunAlongX"/>), 0 off it.</param>
public readonly record struct PlanPlace(int Ring, int Arc, int Turn, int Run);

/// <summary>The plan a house stands on: one or more touching rectangles, read as one outline.</summary>
public sealed class BuildingPlan
{
    private readonly Dictionary<int, BuildingPlan?> storeys = [];
    private readonly Dictionary<Side, (int Origin, int Direction)> handedFrom = [];
    private Dictionary<(int X, int Z), int>? inset;
    private IReadOnlyList<WallSegment>? segments;
    private IReadOnlyList<WingJoint>? joints;
    private PerimeterTrace? perimeter;

    /// <summary>A building of one rectangle, its walls included.</summary>
    public BuildingPlan(ColumnRect walls) : this([new Wing(walls)]) { }

    /// <summary>A building of one or more wings, whose joints <see cref="WingJoints"/> judges.</summary>
    public BuildingPlan(IReadOnlyList<Wing> wings)
    {
        ArgumentOutOfRangeException.ThrowIfZero(wings.Count);
        Wings = [.. wings];
        Cells = Columns.Of([.. Wings.Select(wing => wing.Rect)]);
        Walls = Cells.Rim(Neighbours.Eight);
        Corners = Columns.Where(Bounds, at => Cells.Contains(at) && !Through(at, Side.West) && !Through(at, Side.North));
        InnerCorners = Columns.Where(Bounds, at => Walls.Contains(at) && at.Beside().All(Cells.Contains));
    }

    /// <summary>The rectangles the plan is made of, in the order they were given.</summary>
    public IReadOnlyList<Wing> Wings { get; }

    /// <summary>Every column the plan holds.</summary>
    public Columns Cells { get; }

    /// <summary>The columns a wall stands on.</summary>
    public Columns Walls { get; }

    /// <summary>The columns the building turns away from itself at: no wall carries on through them, on either axis.</summary>
    public Columns Corners { get; }

    /// <summary>The wall columns two wings meet at, with open ground only on a diagonal.</summary>
    public Columns InnerCorners { get; }

    /// <summary>The rectangle round every column the plan holds.</summary>
    public ColumnRect Bounds => Cells.Bounds;

    /// <summary>The plan with every wing's ridge settled for an image turned by <paramref name="turn"/>.</summary>
    public BuildingPlan Settled(Turn turn) => new([.. Wings.Select(wing => wing.Settled(turn))]);

    /// <summary>The plan where <paramref name="frame"/> carries it, each wing's ridge turned with it.</summary>
    public BuildingPlan CarriedBy(Frame frame) => new([.. Wings.Select(wing => new Wing(
        frame.ToMap(wing.Rect), wing.Spec with { Ridge = wing.Ridge?.Turned(frame.Turn) }))]);

    /// <summary>The joints its wings meet their halls at.</summary>
    public IReadOnlyList<WingJoint> Joints => joints ??= WingJoints.Of(this);

    /// <summary>The plan of a storey, counted from 0, where a projecting wing also stands over a lower hall, or null.</summary>
    public BuildingPlan? At(int level)
    {
        if (level <= 0) return this;
        if (storeys.TryGetValue(level, out var standing)) return standing;
        var reaching = Enumerable.Range(0, Wings.Count).Where(wing => Wings[wing].Reaches(level)).ToList();
        return storeys[level] = reaching.Count == 0 ? null : reaching.Count == Wings.Count ? this
            : new BuildingPlan([.. reaching.Select(wing => Wings[wing].Projects ? Wings[wing] with { Rect = WingJoints.Across(this, wing) } : Wings[wing])]);
    }

    /// <summary>The ring one block proud of the outline, corners included, which a footing is laid on.</summary>
    public Columns Around => Cells.Grown(1, Neighbours.Eight).Except(Cells);

    /// <summary>Where a column stands in the plan, measured from its outline.</summary>
    public PlanPlace PlaceOf(Column at)
    {
        var (ring, arc) = ((inset ??= Cells.StepsIn(Neighbours.Eight)).GetValueOrDefault(at, -1), Perimeter.Arc.GetValueOrDefault(at, -1));
        var run = Corners.Contains(at) || InnerCorners.Contains(at) ? GridBoundary.RunsBothWays : arc < 0 ? 0 : Perimeter.Run[arc];
        return new PlanPlace(ring, arc, arc < 0 ? 0 : Perimeter.Turn[arc], run);
    }

    /// <summary>A <see cref="PlanPlace.Arc"/> counted from the left end of the front wall toward its right hand.</summary>
    public int HandedArc(int arc, Side front)
    {
        var length = Perimeter.Turn.Length;
        if (arc < 0 || length == 0) return arc;
        if (!handedFrom.TryGetValue(front, out var from)) handedFrom[front] = from = HandedOrigin(front);
        return ((from.Direction * (arc - from.Origin)) % length + length) % length;
    }

    /// <summary>The straight runs of wall the plan stands in, by facing, then by line, then along it.</summary>
    public IReadOnlyList<WallSegment> Segments => segments ??=
    [
        .. Sides.All.SelectMany(facing => Cells.Where(cell => !Cells.Contains(cell.Toward(facing)))
            .GroupBy(cell => facing.AlongX() ? cell.Z : cell.X, cell => facing.AlongX() ? cell.X : cell.Z).OrderBy(line => line.Key)
            .SelectMany(line => Span.Merged(line.Select(along => Span.FromLast(along, along)))
                .Select(run => new WallSegment(facing, line.Key, run.Min, run.Last)))),
    ];

    /// <summary>The run of wall on a side that reaches a place along it, or the nearest there is.</summary>
    public WallSegment? WallFacing(Side facing, int about, int? line = null) =>
        Segments.Where(wall => wall.Facing == facing)
            .OrderByDescending(wall => wall.Holds(about))
            .ThenBy(wall => line is { } placed ? Math.Abs(wall.Fixed - placed) : 0)
            .ThenByDescending(wall => wall.Length)
            .Select(wall => (WallSegment?)wall).FirstOrDefault();

    private bool Through(Column at, Side side) => Cells.Contains(at.Toward(side)) && Cells.Contains(at.Toward(side.Opposite()));

    private PerimeterTrace Perimeter => perimeter ??= Trace();

    private PerimeterTrace Trace()
    {
        var arc = GridBoundary.TracePerimeter(Cells.Select(cell => (cell.X, cell.Z)));
        var loop = GridBoundary.Loop(arc);
        return new PerimeterTrace(arc,
            [.. loop.Select((_, index) => (int)Math.Round(GridBoundary.TurnAt(loop, index, GridBoundary.CornerWindow)))],
            [.. loop.Select((_, index) => GridBoundary.RunAt(loop, index, GridBoundary.CornerWindow))]);
    }

    private (int Origin, int Direction) HandedOrigin(Side front)
    {
        var wall = Frame.OfSide(Bounds, front);
        int ArcAt(int along) => Perimeter.Arc.GetValueOrDefault(wall.ToMap(new Column(along, -1)), -1);
        var walled = Enumerable.Range(0, Bounds.Along(front).Length).Where(along => ArcAt(along) >= 0).ToList();
        if (walled.Count < 2) return (0, 1);
        var rightward = front.AlongRunsRight(reflected: false);
        var left = rightward ? walled[0] : walled[^1];
        var origin = ArcAt(left);
        return (origin, ArcAt(rightward ? left + 1 : left - 1) == (origin + 1) % Perimeter.Turn.Length ? 1 : -1);
    }

    private sealed record PerimeterTrace(Dictionary<(int X, int Z), int> Arc, int[] Turn, int[] Run);
}
