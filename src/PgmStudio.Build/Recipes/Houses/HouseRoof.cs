using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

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
/// <param name="Part">The part of the house it belongs to.</param>
/// <param name="Material">What the style lays it in.</param>
/// <param name="Slab">The slab of a half course, -1 for none.</param>
/// <param name="Lowest">The lowest course it may take, over the walls of other wings.</param>
/// <param name="Hangs">Whether it hangs outside the building.</param>
public sealed record RoofColumn(RoofSpot Spot, string Part, TerrainMaterial Material, int Slab, int Lowest, bool Hangs)
{
    /// <summary>The column it stands on.</summary>
    public Column At => Spot.At;

    /// <summary>The course it tops out at.</summary>
    public int Crown => Spot.Crown;

    /// <summary>The first course it is laid in.</summary>
    public int From => Math.Max(Spot.Underside, Lowest);
}

/// <summary>How the roof of a wing ends where the wing meets its hall.</summary>
public enum RoofMeeting
{
    /// <summary>It runs on into the slope of the hall's roof.</summary>
    Marches,

    /// <summary>It runs on across the hall to a gable on the far wall.</summary>
    Crosses,

    /// <summary>It ends over its own wall in a gable, as on a building that stands alone.</summary>
    Ends,
}

/// <summary>The union of the wings' roofs, the highest showing, each meeting its hall as <see cref="RoofMeeting"/> says.</summary>
public sealed class HouseRoof
{
    private readonly HouseDesign house;
    private readonly IReadOnlyList<IReadOnlyDictionary<Column, int>> marches;

    /// <summary>The roof over the wings of <paramref name="house"/>.</summary>
    public HouseRoof(HouseDesign house)
    {
        this.house = house;
        Wings = [.. house.Body.Wings.Select((wing, index) => Over(wing, index, wing.Rect))];
        Wings = [.. Wings.Select(roof => Meets(roof, RoofMeeting.Crosses) ? Over(roof.Wing, roof.Index, WingJoints.Across(house.Body, roof.Index)) : roof)];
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

    /// <summary>The blocks of flat roof left on each side of its hole.</summary>
    public const int HoleRim = 2;

    /// <summary>The widest hole a flat roof carries.</summary>
    public const int LargestHole = 4;

    /// <summary>The size of the hole a flat roof carries over a room that wide, in the middle of it.</summary>
    public static int HoleSpan(int span) => Math.Clamp(span - 2 * HoleRim, 2 - span % 2, LargestHole - span % 2);

    /// <summary>How a wing's roof ends toward one side, or null where it meets no hall there.</summary>
    public RoofMeeting? MeetingAt(WingRoof roof, Side end)
    {
        if (WingJoints.Past(house.Body.Joints, roof.Index, end) is not { } joint) return null;
        var hall = Wings[joint.Hall];
        if (roof.Wing.Projects && roof.WallTop >= hall.WallTop) return RoofMeeting.Crosses;
        if (roof.Field.Peak <= hall.Field.Peak) return RoofMeeting.Marches;
        return roof.WallTop > hall.WallTop || hall.Field.Form == RoofForm.Flat ? RoofMeeting.Ends : RoofMeeting.Crosses;
    }

    private bool Meets(WingRoof roof, RoofMeeting how) => roof.Wing.GableEnds.Any(end => MeetingAt(roof, end) == how);

    private WingRoof Over(Wing wing, int index, ColumnRect walls)
    {
        var (worn, top) = (wing.RoofOver(house.Style.Roof), house.WallTopOf(wing));
        return new WingRoof(index, wing, walls,
            new RoofField(worn.Form, walls, worn.Overhang, top + 1, worn.Pitch, house.Front, worn.InHalves, wing.RidgeAlongX),
            top, worn.Slab);
    }

    private Dictionary<Column, int> March(WingRoof roof)
    {
        var marched = new Dictionary<Column, int>();
        foreach (var end in roof.Wing.GableEnds.Where(end => MeetingAt(roof, end) == RoofMeeting.Marches))
            foreach (var edge in roof.Wing.Rect.Strip(end, -1).Cells())
                for (var at = edge.Toward(end); house.Body.Cells.Contains(at); at = at.Toward(end))
                {
                    if (Wings.Any(other => other.Index != roof.Index && other.Walls.Contains(at) && other.Field.At(at).Crown >= roof.Field.At(at).Crown)) break;
                    marched[at] = roof.Field.At(at).Crown;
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
    public RoofColumn CanopyColumn(RoofField canopy, Column at, TerrainMaterial? material)
    {
        var (spot, roof) = (canopy.At(at), house.Style.Roof);
        var verge = IsVerge(spot, Wings.Any(over => over.Field.At(at).Covered) && OnRim(spot));
        return new RoofColumn(spot, verge ? StampParts.CanopyVerge : StampParts.Canopy, material ?? (verge ? roof.Verge : roof.Body), roof.Slab, LowestOver(at), Hangs: false);
    }

    private RoofColumn ColumnOf(WingRoof roof, Column at)
    {
        var spot = roof.Field.At(at);
        var verge = IsVerge(spot, OnRim(spot, marches[roof.Index]));
        return new RoofColumn(spot, verge ? StampParts.Verge : StampParts.Roof, verge ? house.Style.Roof.Verge : house.Style.Roof.Body,
            roof.Slab, LowestOver(at, roof.Index), !house.Ground.Cells.Contains(at));
    }

    private bool IsVerge(RoofSpot spot, bool rim) => rim || (house.Style.Roof.RidgeCap && spot.OnRidge);

    private int LowestOver(Column at, int? except = null) => Wings
        .Where(other => other.Index != except && other.Walls.Contains(at)).Select(other => other.WallTop + 1).DefaultIfEmpty(int.MinValue).Max();

    private bool PastMarch(WingRoof roof, Column at) =>
        roof.Wing.GableEnds.Any(end => roof.Wing.Rect.InFrom(end, at) < 0 && MeetingAt(roof, end) == RoofMeeting.Marches);

    private bool Overtopped(WingRoof roof, Column at)
    {
        var crown = roof.Field.At(at).Crown;
        return Wings.Any(other => other.Index != roof.Index
            && ((other.Field.At(at).Covered && other.Field.At(at).Crown > crown
                    && (other.Walls.Contains(at) || (!roof.Walls.Contains(at) && HangsAway(roof, other, at))))
                || (marches[other.Index].TryGetValue(at, out var marched) && marched > crown)));
    }

    private static bool HangsAway(WingRoof roof, WingRoof over, Column at) => over.WallTop <= roof.WallTop ? over.Field.At(at).PastVerge
        : over.Walls.Contains(Sides.All.Aggregate(at, (near, side) => near.Toward(side, Math.Min(0, roof.Walls.InFrom(side, near)))));

    private bool OnRim(RoofSpot spot, IReadOnlyDictionary<Column, int>? marched = null) => spot.At.Beside(Neighbours.Eight).Any(next =>
        !spot.Roof.Plan.Contains(next) && marched?.ContainsKey(next) != true && !Meets(next, spot.Underside, spot.Crown));

    private bool Meets(Column at, int underside, int crown) => Wings.Any(other =>
        (other.Field.At(at).Covered && other.Field.At(at).Crown >= underside - 1 && other.Field.At(at).Underside <= crown + 1)
        || (marches[other.Index].TryGetValue(at, out var marched) && marched >= underside - 1 && marched <= crown + 1));
}
