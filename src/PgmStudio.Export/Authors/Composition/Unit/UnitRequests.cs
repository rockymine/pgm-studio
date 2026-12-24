using PgmStudio.Build.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>A box to lay against the hub, before it has a place.</summary>
/// <param name="Id">The name its box gets.</param>
/// <param name="Role">A <see cref="TeamRoles"/> word.</param>
/// <param name="Side">The side of the hub it docks on.</param>
/// <param name="Size">Its size seen from the hub.</param>
/// <param name="Wool">What a wool box is filled with, or null.</param>
/// <param name="Toward">The end of its side it stands at, or null.</param>
public sealed record NeighbourRequest(string Id, string Role, UnitSide Side, BoxSize Size, WoolFill? Wool = null, UnitSide? Toward = null)
{
    /// <summary>Whether its form has one entry and the rest of it may reach past its ground.</summary>
    public bool DocksByItsEntry => Wool?.Family is CompoundForm.L or CompoundForm.Donut;

    /// <summary>This wool as a straight lane, which takes the least of the hub's side.</summary>
    public NeighbourRequest Compact(ComposeEnvelope envelope)
    {
        var least = ShapeEmitter.RoomDepthCells + WallPlacer.LaneCells(envelope.Cell);
        var most = Math.Max(least, WoolDesign.MostDepth(ShapeEmitter.RoomDepthCells));
        return this with { Size = new(envelope.WoolLaneWidth, Math.Clamp(Size.Depth, least, most)), Wool = WoolFill.Straight };
    }

    /// <summary>The box laid at <paramref name="rect"/>.</summary>
    public Box Box(ColumnRect rect, ComposeEnvelope envelope) =>
        new(Id, Role, rect, Role == TeamRoles.Wool ? envelope.WoolLaneWidth : envelope.LaneWidth, Wool: Wool);
}

/// <summary>Draws what is laid round a hub.</summary>
/// <param name="envelope">The sizes of the board.</param>
/// <param name="rng">Its draws.</param>
public sealed class UnitRequests(ComposeEnvelope envelope, ComposeRng rng)
{
    private readonly int cell = envelope.Cell;
    private readonly int lane = envelope.LaneWidth;

    /// <summary>The spawn, the wools and the front line round a hub of <paramref name="hub"/> cells, in the order they are laid.</summary>
    /// <param name="plan">The side of each.</param>
    /// <param name="hub">The size of the hub seen from its front.</param>
    /// <param name="frontDepth">The depth of the front line.</param>
    /// <param name="front">The stretches of the hub's front that hold ground.</param>
    public IReadOnlyList<NeighbourRequest> Sample(UnitPlan plan, BoxSize hub, int frontDepth, IReadOnlyList<Span> front)
    {
        var run = rng.Pick(new[] { ComposerNumbers.SpawnLane.LeastCells(cell), ComposerNumbers.SpawnLane.MostCells(cell) });
        var requests = new List<NeighbourRequest> { new("spawn", TeamRoles.Spawn, plan.Spawn, SpawnBoxEmitter.Size(lane, run)) };
        var design = new WoolDesign(envelope.WoolLaneWidth, cell, rng);
        for (var index = 0; index < plan.Wools.Count; index++)
        {
            var side = plan.Wools[index];
            var wool = design.Draw(side is UnitSide.Front or UnitSide.Back ? hub.Along : hub.Depth, envelope.BoxLand(ComposerNumbers.WoolLand));
            requests.Add(new($"wool-{(char)('a' + index)}", TeamRoles.Wool, side, wool.Size, wool.Fill));
        }
        requests = SpawnBehindDonut(requests);
        requests.Add(new("frontline", TeamRoles.FrontLine, UnitSide.Front, new(FrontWidth(hub.Along, front), frontDepth)));
        return requests;
    }

    private int FrontWidth(int hub, IReadOnlyList<Span> front)
    {
        var full = Math.Max(lane, hub);
        var closing = Math.Min(full, WidthToClose(front, lane));
        var even = MidCarver.LateralFlip(envelope.Symmetry);
        if (even && closing % 2 != 0) closing = Math.Min(full, closing + 1);
        var least = Math.Max(Math.Min(ComposerNumbers.FrontLineWidth.LeastCells(cell), full), closing);
        var width = rng.NextBool(ComposerNumbers.FullFrontLine)
            ? full
            : rng.NextInt(least, Math.Max(least, full + ComposerNumbers.FrontLinePastHub.MostCells(cell)) + 1);
        return even && width % 2 != 0 ? width - 1 : width;
    }

    /// <summary>The least width that closes every bay between <paramref name="front"/> and rests a lane on each side of them.</summary>
    public static int WidthToClose(IReadOnlyList<Span> front, int lane) =>
        front.Count < 2 ? 0 : Math.Max(0, front[^1].Min - front[0].Max + 2 * ComposerNumbers.FrontLineShared.Lowest * lane);

    private static List<NeighbourRequest> SpawnBehindDonut(List<NeighbourRequest> requests)
    {
        var donut = requests.FindIndex(request => request.Wool?.Family == CompoundForm.Donut);
        if (donut < 0) return requests;
        var spawn = requests[0].Side;
        var traded = requests.ConvertAll(request => request with
        {
            Side = request.Side == spawn ? UnitSide.Back : request.Side == UnitSide.Back ? spawn : request.Side,
        });
        if (traded[donut].Side == UnitSide.Back)
        {
            var beside = traded.FindIndex(request => request.Role == TeamRoles.Wool && request.Side is UnitSide.Left or UnitSide.Right);
            if (beside < 0) return requests;
            (traded[donut], traded[beside]) = (traded[donut] with { Side = traded[beside].Side }, traded[beside] with { Side = UnitSide.Back });
        }
        traded[0] = traded[0] with { Toward = traded[donut].Side };
        return traded;
    }
}
