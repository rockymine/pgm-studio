using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>One storey of a house where it stands.</summary>
/// <param name="Style">The storey as the style states it.</param>
/// <param name="Plan">The plan of the wings that reach it.</param>
/// <param name="FloorY">The course its floor lies on.</param>
/// <param name="Courses">How many courses of wall it has.</param>
public sealed record HouseStorey(Storey Style, BuildingPlan Plan, int FloorY, int Courses)
{
    /// <summary>The columns the posts between its corners stand in.</summary>
    public IReadOnlySet<Column> Bays { get; } =
        Plan.Segments.SelectMany(wall => Style.BaysAlong(wall.Lo, wall.Hi).Select(cell => wall[cell])).ToHashSet();

    /// <summary>What a wall column is at a course, or null where the wall stays open.</summary>
    public string? PartAt(Column at, int course) =>
        Style.Posts && (Plan.Corners.Contains(at) || Plan.InnerCorners.Contains(at)) ? StampParts.Post
        : Style.IsHead(course) ? StampParts.Head
        : Bays.Contains(at) ? StampParts.Bay
        : Style.Open?.Holds(course) == true ? null : StampParts.Wall;

    /// <summary>Whether a cell of a run is a bay post or the block of wall either side of one.</summary>
    public bool NearBay(WallSegment wall, int along) => Enumerable.Range(along - 1, 3).Any(cell => Bays.Contains(wall[cell]));
}

/// <summary>A house style settled on a plan: what the builders of its parts share.</summary>
public sealed class HouseDesign
{
    private ILookup<Column, RoofColumn>? ridges;

    /// <summary>The least depth a porch leaves the walls: both walls and two blocks between them.</summary>
    public const int LeastBodyAcross = 4;

    /// <summary>Settles the style of <paramref name="stated"/> on its plan.</summary>
    public HouseDesign(StatedHouse stated)
    {
        (Ground, FloorY, Style, Color, var doors) = (stated.Plan, stated.FloorY, stated.Style, stated.Color, stated.Doors);
        var (ground, style) = (Ground, Style);
        Front = FrontOf(doors, style, ground.Bounds);
        (Body, Deck) = PorchTaken(ground, style.Porch, Front);
        FrontWall = FrontWallOf(Body);
        Openings = HouseDoorways.Of(doors, style, Body, FrontWall);
        Storeys = Settle();
        DoorHeight = Math.Min(
            doors is { Count: > 0 } ? style.Doorway.Height : Math.Max(HouseDoorways.LeastHeight, style.Doorway.Height), Math.Max(1, Storeys[0].Style.Headroom));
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

    /// <summary>Its form.</summary>
    public HouseStyle Style { get; }

    /// <summary>The dye of a coloured door, -1 for none.</summary>
    public int Color { get; }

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

    /// <summary>The roof over every wing.</summary>
    public HouseRoof Roof { get; }

    /// <summary>The highest storey a wing reaches.</summary>
    public HouseStorey TopStoreyOf(Wing wing) => Storeys[(wing.StoreysHigh <= 0 ? Storeys.Count : Math.Min(wing.StoreysHigh, Storeys.Count)) - 1];

    /// <summary>The last course of a wing's walls, which its roof stands on.</summary>
    public int WallTopOf(Wing wing)
    {
        var top = TopStoreyOf(wing);
        return top.FloorY + top.Style.Courses(topmost: true);
    }

    /// <summary>The run of wall <paramref name="plan"/> has toward the front, nearest the middle of that side.</summary>
    public WallSegment? FrontWallOf(BuildingPlan plan) => plan.WallFacing(Front, HouseDoorways.TwiceMiddle(plan, Front) / 2);

    /// <summary>Where a block of a part stands in the plan its part follows, a roof read along its ridge.</summary>
    /// <param name="part">The part, a word of <see cref="StampParts.OfHouse"/>.</param>
    /// <param name="at">The column, as the house is drawn.</param>
    /// <param name="y">The course.</param>
    public EdgePlace PlaceOf(string part, Column at, int y)
    {
        var plan = part switch
        {
            StampParts.Foundation or StampParts.Footing => Ground,
            StampParts.Canopy or StampParts.CanopyVerge or StampParts.PorchPost or StampParts.Rail => Deck ?? Body,
            StampParts.Floor or StampParts.Border or StampParts.Inlay => Storeys.LastOrDefault(storey => storey.FloorY <= y)?.Plan ?? Body,
            StampParts.Wall or StampParts.Head or StampParts.Post or StampParts.Bay => Storeys.LastOrDefault(storey => storey.FloorY < y)?.Plan ?? Body,
            _ => Body,
        };
        var place = plan.PlaceOf(at);
        return place with
        {
            Arc = plan.HandedArc(place.Arc, Front),
            Run = part switch
            {
                StampParts.Roof or StampParts.Verge => RidgeOver(at, y) ?? place.Run,
                StampParts.Canopy or StampParts.CanopyVerge => plan.Wings[0].RidgeAlongX ? GridBoundary.RunAlongX : GridBoundary.RunAlongZ,
                _ => place.Run,
            },
        };
    }

    private int? RidgeOver(Column at, int y) => (ridges ??= Roof.Columns.ToLookup(column => column.At))[at]
        .Where(column => y <= column.Crown && y >= Math.Min(column.From, column.Crown - 1)).Select(column => (int?)column.Spot.Roof.RidgeRun).LastOrDefault();

    /// <summary>The wall a house fronts on where nothing says: one of its longer sides.</summary>
    public static Side DefaultFront(ColumnRect walls) => walls.Depth <= walls.Width ? Side.North : Side.West;

    private static Side FrontOf(IReadOnlyList<RoomDoor>? doors, HouseStyle style, ColumnRect ground)
    {
        if (style.Porch?.Edge is { } porch) return porch;
        if (doors is { Count: > 0 }) return doors[0].Edge;
        return style.Front ?? DefaultFront(ground);
    }

    private List<HouseStorey> Settle()
    {
        var styles = Style.Storeys;
        var settled = new List<HouseStorey>();
        for (var level = 0; level < styles.Count && Body.At(level) is { } plan; level++)
        {
            var storey = styles[level];
            settled.Add(new HouseStorey(storey, plan, FloorY + Style.StoreyFloors[level], storey.Courses(level == styles.Count - 1)));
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
