using PgmStudio.Build.Composition;
using PgmStudio.Export.Authors.Composition;
using PgmStudio.Data.Compose;
using FastEndpoints;
using PgmStudio.Contracts;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Build.Render;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/shapes/probe: lays one form in a wool box and answers with its picture, or with the findings that refuse it.</summary>
[Operation(Area.Shapes, "Emit one knob combination and report what came out")]
public sealed class ShapeProbeEndpoint : EndpointWithoutRequest<ShapeProbeResult>
{
    /// <summary>Pixels a block takes in the probe: larger than a catalog card, since one shape has the panel to itself.</summary>
    private const int ProbeScale = 3;

    public override void Configure()
    {
        Get("/shapes/probe");
        Description(b => b.Reads(
            new QueryWord("family", "The shape family to emit. Absent is `i`.",
                [.. ShapeEmitter.Families.Select(family => family.Word())]),
            new QueryWord("w", "The box's width, in cells. Absent is 8, and out of range clamps.", Min: 1, Max: 64),
            new QueryWord("h", "The box's height, in cells. Absent is 8, and out of range clamps.", Min: 1, Max: 64),
            new QueryWord("laneWidth", "The lane width, in cells. Absent is 2, and out of range clamps.", Min: 1, Max: 8),
            new QueryWord("mouth", "The edge the box is entered through. One of `north`, `south`, `west`, `east`; absent, or one that will not read, is `north`.",
                EdgeWords.All),
            new QueryWord("flip", "Mirror the shape across its axis.", Value: QueryValue.Flag),
            new QueryWord("woolAtEnd", "Put the wool at an end of the shape rather than in its middle — the U, H, clamp "
                + "and donut variant.", Value: QueryValue.Flag),
            new QueryWord("sideTuck", "Tuck the room beside the corridor rather than in line with it — I, Z and "
                + "scythe only.", Value: QueryValue.Flag),
            new QueryWord("attachW", "The width of the hub's entry, in cells — donut and scythe only. Absent is 0, "
                + "and out of range clamps.", Min: 0, Max: 8)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var familyToken = Query<string?>("family", isRequired: false) ?? "i";
        if (!Enum.TryParse<CompoundForm>(familyToken, ignoreCase: true, out var family) ||
            !ShapeEmitter.Families.Contains(family))
        {
            await Refusals.UnreadableAsync(HttpContext, "unknown family",
                $"shape family '{familyToken}' is not one of the families the probe draws", ct, field: "family");
            return;
        }

        var boxW = Math.Clamp(Query<int?>("w", isRequired: false) ?? 8, 1, 64);
        var boxH = Math.Clamp(Query<int?>("h", isRequired: false) ?? 8, 1, 64);
        var laneWidth = Math.Clamp(Query<int?>("laneWidth", isRequired: false) ?? 2, 1, 8);
        var flip = Query<bool?>("flip", isRequired: false) ?? false;
        var woolAtEnd = Query<bool?>("woolAtEnd", isRequired: false) ?? false;
        var sideTuck = Query<bool?>("sideTuck", isRequired: false) ?? false;
        var attachW = Math.Clamp(Query<int?>("attachW", isRequired: false) ?? 0, 0, 8);
        var mouth = SideWords.OfWord(Query<string?>("mouth", isRequired: false)) ?? Side.North;

        var placement = sideTuck ? RoomPlacement.SideTuck : RoomPlacement.Inline;
        var fill = new WoolFill(family, placement, flip, woolAtEnd, attachW);
        var box = new Box("wool", TeamRoles.Wool, ColumnRect.FromSize(0, 0, boxW, boxH), laneWidth, Wool: fill);
        if (BoxFiller.Fill(box, mouth, out var refused) is not { } compound)
        {
            await Send.ResponseAsync(new ShapeProbeResult(null, refused, 0, []), cancellation: ct);
            return;
        }

        var sketch = ComposedSketch.Of(UnitRects.AsPlan(compound, "probe"));
        var svg = LayoutPicture.Svg(sketch.Layout.ToJson(), sketch.Intent, ProbeScale);
        var parts = compound.Rects.Select(p => p.Part).ToList();
        await Send.ResponseAsync(
            new ShapeProbeResult(svg, [], BoxFiller.Land(compound), parts), cancellation: ct);
    }
}

/// <summary>
/// GET /api/shapes/probe/schema — the knob surface the panel drives: every family the emitter builds, its
/// minimum box, which optional knobs it accepts, and whether the production menu admits it. Served rather than
/// restated client-side so a family gaining a knob does not need a matching edit in the page.
/// </summary>
[Operation(Area.Shapes, "List the knobs each shape family takes")]
public sealed class ShapeProbeSchemaEndpoint : EndpointWithoutRequest<ShapeProbeSchema>
{
    public override void Configure() { Get("/shapes/probe/schema"); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        const int laneWidth = 2;
        var families = ShapeEmitter.Families
            .Select(f =>
            {
                var (along, depth) = WoolBoxEmitter.Least(WoolFill.Straight with { Family = f }, laneWidth);
                return new ShapeFamilyDto(
                    f.Word(), f.ToString(), along, depth,
                    FillMenu.For(TeamRoles.Wool).Contains(f), KnobsOf(f));
            })
            .ToList();

        await Send.ResponseAsync(
            new ShapeProbeSchema(families, EdgeWords.All, 2, 5), cancellation: ct);
    }

    /// <summary>The optional knobs a family accepts, from the emitter's own guards: the side-tuck room is
    /// I/Z/scythe only, the wool-at-an-end is the U/H/clamp/donut variant, and the attachment width is the
    /// donut's hub-entry. A knob absent here is one the emitter rejects for that family outright.</summary>
    private static IReadOnlyList<string> KnobsOf(CompoundForm family)
    {
        var knobs = new List<string> { "flip" };
        if (family is CompoundForm.I or CompoundForm.Z or CompoundForm.Scythe) knobs.Add("sideTuck");
        if (family is CompoundForm.U or CompoundForm.H or CompoundForm.Clamp or CompoundForm.Donut) knobs.Add("woolAtEnd");
        if (family is CompoundForm.Donut or CompoundForm.Scythe) knobs.Add("attachW");
        return knobs;
    }
}
