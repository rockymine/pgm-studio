using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Painting;

namespace PgmStudio.Build.Houses;

/// <summary>One storey of a house where it stands.</summary>
/// <param name="Style">The storey as the style states it.</param>
/// <param name="Plan">The plan of the wings that reach it.</param>
/// <param name="FloorY">The course its floor lies on.</param>
/// <param name="Courses">How many courses of wall it has.</param>
/// <param name="Wall">What its walls are laid in.</param>
/// <param name="Post">What stands at its corners, or null for corners that are wall.</param>
/// <param name="Windows">The windows cut through its walls.</param>
public sealed record HouseStorey(
    Storey Style, BuildingPlan Plan, int FloorY, int Courses, RoomPart Wall, TerrainMaterial? Post, WindowStyle Windows)
{
    /// <summary>What its bay posts are laid in, or null where it has none.</summary>
    public TerrainMaterial? BayPost => Style.Bays is { } bays ? bays.Post ?? Post : null;

    /// <summary>The columns its bay posts stand in, between the corners.</summary>
    public IReadOnlySet<Column> Bays { get; } = BaysOf(Style, Plan, Style.Bays?.Post ?? Post);

    /// <summary>What the corner or bay post at a wall column is laid in, or null where it is wall.</summary>
    public TerrainMaterial? PostAt(Column at, int course) =>
        Post is not null && (Plan.Corners.Contains(at) || Plan.InnerCorners.Contains(at)) ? Post
        : !Style.IsHead(course) && Bays.Contains(at) ? BayPost : null;

    /// <summary>Whether a cell of a run is a bay post or the block of wall either side of one.</summary>
    public bool NearBay(WallSegment wall, int along) => Enumerable.Range(along - 1, 3).Any(cell => Bays.Contains(wall[cell]));

    private static HashSet<Column> BaysOf(Storey style, BuildingPlan plan, TerrainMaterial? post) =>
        style.Bays is { } bays && post is not null
            ? [.. plan.Segments.SelectMany(wall => bays.Along(wall.Lo, wall.Hi).Select(cell => wall[cell]))]
            : [];
}

/// <summary>A house style settled on a plan: what the builders of its parts share.</summary>
public sealed class HouseDesign
{
    /// <summary>The least depth a porch leaves the walls: both walls and two blocks between them.</summary>
    public const int LeastBodyAcross = 4;

    /// <summary>Settles <paramref name="style"/> on <paramref name="ground"/>.</summary>
    public HouseDesign(BuildingPlan ground, int floorY, HouseStyle style, int color, IReadOnlyList<RoomDoor>? doors, Turn turn, Fold? symmetry)
    {
        (Ground, FloorY, Style, Color, Turn, Symmetry) = (ground, floorY, style, color, turn, symmetry);
        Front = FrontOf(doors, style, ground.Bounds, turn);
        (Body, Deck) = PorchTaken(ground, style.Porch, Front);
        (Body, Deck) = (Body.Settled(turn), Deck?.Settled(turn));
        FrontWall = FrontWallOf(Body);
        Openings = HouseDoorways.Of(doors, style, Body, FrontWall, Reflected);
        Storeys = Settle();
        DoorHeight = Math.Min(
            doors is { Count: > 0 } ? style.Doorway.Height : Math.Max(3, style.Doorway.Height), Math.Max(1, Storeys[0].Style.Headroom));
        Roof = new HouseRoof(this);
    }

    /// <summary>The plan of the whole house, porch included.</summary>
    public BuildingPlan Ground { get; }

    /// <summary>The plan the walls keep.</summary>
    public BuildingPlan Body { get; }

    /// <summary>The strip the walls gave up to a porch, or null for none.</summary>
    public BuildingPlan? Deck { get; }

    /// <summary>The course a player walks on inside.</summary>
    public int FloorY { get; }

    /// <summary>The house's parts and materials.</summary>
    public HouseStyle Style { get; }

    /// <summary>The dye of a team tinted material, -1 for none.</summary>
    public int Color { get; }

    /// <summary>How the house is turned from the authored one.</summary>
    public Turn Turn { get; }

    /// <summary>The board's symmetry, or null for none.</summary>
    public Fold? Symmetry { get; }

    /// <summary>Whether the turn swaps the hands of the house.</summary>
    public bool Reflected => Turn.Reflects();

    /// <summary>The side the house fronts on.</summary>
    public Side Front { get; }

    /// <summary>The run of wall the house fronts on, if any faces that way.</summary>
    public WallSegment? FrontWall { get; }

    /// <summary>The doorways cut through the ground storey.</summary>
    public IReadOnlyList<WallOpening> Openings { get; }

    /// <summary>How many courses tall a doorway is.</summary>
    public int DoorHeight { get; }

    /// <summary>The storeys any wing reaches, bottom up.</summary>
    public IReadOnlyList<HouseStorey> Storeys { get; }

    /// <summary>What a gable face is laid in where the roof names nothing: the top course of the last storey's wall.</summary>
    public RoomPart TopWall => Style.ResolvedStoreys[^1].Wall ?? Style.Wall;

    /// <summary>The roof over every wing.</summary>
    public HouseRoof Roof { get; }

    /// <summary>The last course of a wing's walls, which its roof stands on.</summary>
    public int WallTopOf(Wing wing)
    {
        var storeys = Style.ResolvedStoreys;
        var top = (wing.StoreysHigh <= 0 ? storeys.Count : Math.Min(wing.StoreysHigh, storeys.Count)) - 1;
        return FloorY + Style.StoreyFloors[top] + storeys[top].Courses(topmost: true);
    }

    /// <summary>The run of wall <paramref name="plan"/> has toward the front, nearest the middle of that side.</summary>
    public WallSegment? FrontWallOf(BuildingPlan plan) => plan.WallFacing(Front, HouseDoorways.TwiceMiddle(plan, Front) / 2);

    /// <summary>The wall a house fronts on where nothing says: one of its longer sides.</summary>
    public static Side DefaultFront(ColumnRect walls) => walls.Depth <= walls.Width ? Side.North : Side.West;

    private static Side FrontOf(IReadOnlyList<RoomDoor>? doors, HouseStyle style, ColumnRect ground, Turn turn)
    {
        if (style.Porch?.Edge is { } porch) return porch.Turned(turn);
        if (doors is { Count: > 0 }) return doors[0].Edge;
        return (style.Front ?? DefaultFront(new Frame(default, turn).Inverse().ToMap(ground))).Turned(turn);
    }

    private List<HouseStorey> Settle()
    {
        var styles = Style.ResolvedStoreys;
        var settled = new List<HouseStorey>();
        for (var level = 0; level < styles.Count && Body.At(level) is { } plan; level++)
        {
            var storey = styles[level];
            settled.Add(new HouseStorey(storey, plan, FloorY + Style.StoreyFloors[level], storey.Courses(level == styles.Count - 1),
                storey.Wall ?? Style.Wall, storey.Post ?? Style.Post, (storey.Windows ?? Style.Windows).Turned(Turn)));
        }
        return settled;
    }

    private static (BuildingPlan Body, BuildingPlan? Deck) PorchTaken(BuildingPlan ground, PorchStyle? porch, Side front)
    {
        if (porch is not { Depth: > 0 } || ground.Wings.Count > 1) return (ground, null);
        var walls = ground.Bounds;
        var across = walls.Across(front).Length;
        var depth = Math.Min(porch.Depth, across - LeastBodyAcross);
        if (depth <= 0) return (ground, null);

        var along = walls.Along(front).Length;
        var inset = 2 * porch.Inset < along ? Math.Max(0, porch.Inset) : 0;
        var deck = Sides.All.Where(side => side.AlongX() != front.AlongX())
            .Aggregate(walls.Strip(front, -depth), (kept, side) => kept.Intersect(walls.Strip(side, inset - along)) ?? kept);
        return (new BuildingPlan(walls.Strip(front.Opposite(), depth - across)), new BuildingPlan(deck));
    }
}
