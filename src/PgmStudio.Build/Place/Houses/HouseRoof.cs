using PgmStudio.Build.Painting;
using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Houses;

/// <summary>The roof of one wing.</summary>
/// <param name="Index">The wing's place in the plan.</param>
/// <param name="Wing">The wing.</param>
/// <param name="Walls">The columns it stands over, a hall it projects across included.</param>
/// <param name="Field">Its height over every column.</param>
/// <param name="WallTop">The last course of the wing's walls.</param>
/// <param name="Slab">The slab it climbs in halves with, or -1 for whole courses.</param>
public sealed record WingRoof(int Index, Wing Wing, ColumnRect Walls, RoofField Field, int WallTop, int Slab);

/// <summary>One column of a roof as it is laid.</summary>
/// <param name="Spot">The roof it belongs to, at the column it stands on.</param>
/// <param name="Material">What it is laid in.</param>
/// <param name="Slab">The slab of a half course, -1 for none.</param>
/// <param name="Lowest">The lowest course it may take, over the walls of other wings.</param>
/// <param name="Hangs">Whether it hangs outside the building.</param>
public sealed record RoofColumn(RoofSpot Spot, TerrainMaterial Material, int Slab, int Lowest, bool Hangs)
{
    /// <summary>The column it stands on.</summary>
    public Column At => Spot.At;

    /// <summary>The course it tops out at.</summary>
    public int Crown => Spot.Crown;

    /// <summary>The first course it is laid in.</summary>
    public int From => Math.Max(Spot.Underside, Lowest);
}

/// <summary>The union of the wings' roofs, the highest showing, each marching or projecting into the hall at its gable end.</summary>
public sealed class HouseRoof
{
    private readonly HouseDesign house;
    private readonly IReadOnlyList<WingJoint> joints;
    private readonly IReadOnlyList<IReadOnlyDictionary<Column, int>> marches;

    /// <summary>The roof over the wings of <paramref name="house"/>.</summary>
    public HouseRoof(HouseDesign house)
    {
        this.house = house;
        joints = WingJoints.Of(house.Body);
        Wings = [.. house.Body.Wings.Select(Over)];
        marches = [.. Wings.Select(March)];
        Columns = [.. Wings.SelectMany(Shown), .. Wings.SelectMany(roof => marches[roof.Index].Keys.Select(at => ColumnOf(roof, at)))];
        Bases = Columns.Where(column => column.Crown >= column.From).GroupBy(column => column.At)
            .ToDictionary(laid => laid.Key, laid => laid.Min(column => column.From));
    }

    /// <summary>The roof of each wing, in the order of the plan.</summary>
    public IReadOnlyList<WingRoof> Wings { get; }

    /// <summary>Every column the roof is laid in, in the order it is laid.</summary>
    public IReadOnlyList<RoofColumn> Columns { get; }

    /// <summary>The lowest course the roof takes over each column it is laid on, which a wall stops under.</summary>
    public IReadOnlyDictionary<Column, int> Bases { get; }

    /// <summary>The size of the hole a flat roof carries over a room that wide.</summary>
    public static int HoleSpan(int span) => span % 2 == 0 ? Math.Clamp(span - 4, 2, 4) : Math.Clamp(span - 4, 1, 3);

    private WingRoof Over(Wing wing, int index)
    {
        var (worn, top) = (wing.RoofOver(house.Style.Roof), house.WallTopOf(wing));
        var walls = wing.Projects ? wing.GableEnds.Aggregate(wing.Rect, (reached, end) => Across(reached, index, end)) : wing.Rect;
        return new WingRoof(index, wing, walls,
            new RoofField(worn.Form, walls, worn.Overhang, top + 1, worn.Pitch, house.Front, worn.InHalves, wing.RidgeAlongX, house.Reflected),
            top, worn.Slab);
    }

    private ColumnRect Across(ColumnRect walls, int wing, Side end)
    {
        if (WingJoints.Past(joints, wing, end) is not { } joint) return walls;
        var farWall = house.Body.Wings[joint.Hall].Rect.Strip(end, -1);
        return walls.Around(walls.Strip(end, Math.Max(0, -walls.InFrom(end, farWall.Centre))));
    }

    private Dictionary<Column, int> March(WingRoof roof)
    {
        var marched = new Dictionary<Column, int>();
        var (wing, rect) = (roof.Wing, roof.Wing.Rect);
        if (wing.Projects) return marched;
        foreach (var end in wing.GableEnds.Where(end => WingJoints.Past(joints, roof.Index, end) is not null))
            foreach (var edge in rect.Strip(end, -1).Cells())
            {
                var fromEave = Sides.All.Where(side => side.AlongX() != end.AlongX()).Min(side => rect.InFrom(side, edge));
                for (var at = edge.Toward(end); edge.StepsTo(at) <= fromEave && house.Body.Cells.Contains(at); at = at.Toward(end))
                {
                    if (Wings.Any(other => other.Index != roof.Index && other.Walls.Contains(at) && other.Field.At(at).Crown >= roof.Field.At(at).Crown)) break;
                    marched[at] = roof.Field.At(at).Crown;
                }
            }
        return marched;
    }

    private IEnumerable<RoofColumn> Shown(WingRoof roof)
    {
        var body = house.Body.Bounds;
        ColumnRect? hole = house.Style.Roof is { Hole: true, Form: RoofForm.Flat } ? body.Middle(HoleSpan(body.Width), HoleSpan(body.Depth)) : null;
        return roof.Field.Plan.Cells()
            .Where(at => hole?.Contains(at) != true && !PastMarch(roof, at) && !Overtopped(roof, at)).Select(at => ColumnOf(roof, at));
    }

    /// <summary>One column of a porch canopy, in its own material or that of the roof.</summary>
    public RoofColumn CanopyColumn(RoofField canopy, Column at, TerrainMaterial? material) => new(canopy.At(at),
        material ?? MaterialAt(canopy.At(at), Wings.Any(roof => roof.Field.At(at).Covered) && OnRim(canopy.At(at))), house.Style.Roof.Slab, LowestOver(at), Hangs: false);

    private RoofColumn ColumnOf(WingRoof roof, Column at) => new(
        roof.Field.At(at), MaterialAt(roof.Field.At(at), OnRim(roof.Field.At(at), marches[roof.Index])), roof.Slab, LowestOver(at, roof.Index), !house.Ground.Cells.Contains(at));

    private TerrainMaterial MaterialAt(RoofSpot spot, bool rim) =>
        rim || (house.Style.Roof.RidgeCap && spot.OnRidge) ? house.Style.Roof.Verge : house.Style.Roof.Body;

    private int LowestOver(Column at, int? except = null) => Wings
        .Where(other => other.Index != except && other.Wing.Rect.Contains(at)).Select(other => other.WallTop + 1).DefaultIfEmpty(int.MinValue).Max();

    private bool PastMarch(WingRoof roof, Column at) => !roof.Wing.Projects
        && roof.Wing.GableEnds.Any(end => roof.Wing.Rect.InFrom(end, at) < 0 && WingJoints.Past(joints, roof.Index, end) is not null);

    private bool Overtopped(WingRoof roof, Column at)
    {
        var crown = roof.Field.At(at).Crown;
        return Wings.Any(other => other.Index != roof.Index
            && ((other.Field.At(at).Covered && other.Field.At(at).Crown > crown
                    && (other.Walls.Contains(at) || (!roof.Walls.Contains(at) && other.Field.At(at).PastVerge)))
                || (marches[other.Index].TryGetValue(at, out var marched) && marched > crown)));
    }

    private bool OnRim(RoofSpot spot, IReadOnlyDictionary<Column, int>? marched = null) => spot.At.Beside().Any(next =>
        !spot.Roof.Plan.Contains(next) && marched?.ContainsKey(next) != true && !Meets(next, spot.Underside, spot.Crown));

    private bool Meets(Column at, int underside, int crown) => Wings.Any(other =>
        (other.Field.At(at).Covered && other.Field.At(at).Crown >= underside - 1 && other.Field.At(at).Underside <= crown + 1)
        || (marches[other.Index].TryGetValue(at, out var marched) && marched >= underside - 1 && marched <= crown + 1));
}
