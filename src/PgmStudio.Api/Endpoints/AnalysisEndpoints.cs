using PgmStudio.Geom;
using PgmStudio.Render.Debug;
using PgmStudio.Import;
using PgmStudio.Build.Render;
using PgmStudio.Export;
using FastEndpoints;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom.Render;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;
using PgmStudio.Render.Colour;

namespace PgmStudio.Api.Endpoints;

using Dict = Dictionary<string, object?>;

/// <summary>GET /api/map/{slug}/regions — derived region facets + category counts.</summary>
[Operation(Area.Configure, "List the map's regions and their category counts")]
public sealed class RegionsEndpoint(MapRepository repo, MapReader reader) : EndpointWithoutRequest<RegionsDto>
{
    public override void Configure() { Get("/map/{slug}/regions"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.WithDocOfRouteAsync(reader, HttpContext, ct) is not (_, { } doc)) return;

        var facets = RegionCategorizer.DeriveFacets(doc);
        var dto = new RegionsDto(
            facets.ToDictionary(kv => kv.Key, kv => new RegionFacetDto(kv.Value.Category, kv.Value.Roles, kv.Value.Subtype)),
            facets.Values.GroupBy(f => f.Category).ToDictionary(g => g.Key, g => g.Count()));
        await Send.OkAsync(dto, ct);
    }
}

/// <summary>GET /api/map/{slug}/editability — which columns a player may edit and what makes each one
/// editable, plus what the pass has to say about the result (<c>EZ1</c> on a drawn map only, <c>EZ3</c> and
/// <c>EZ4</c>).</summary>
[Queued]
[Operation(Area.Configure, "Say which columns a player may edit, and why")]
public sealed class EditabilityEndpoint(MapRepository repo, MapReader reader, FeatureData feature) : EndpointWithoutRequest<EditabilityDto>
{
    public override void Configure() { Get("/map/{slug}/editability"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.WithDocOfRouteAsync(reader, HttpContext, ct) is not ({ } map, { } doc)) return;

        await feature.ProjectAsync(map.Id, doc, ct);
        var (zones, segments) = await feature.ZonesAsync(map.Id, doc, ct);

        // Dead ground is a walk read, asked of a drawn map that has a scan to say where ground stands.
        var walk = segments is null ? null : await feature.WalkAsync(map.Id, doc, ct);
        IReadOnlyList<Finding> findings = segments is null
            ? []
            : [.. walk is null ? Findings.None : DeadGround.Check(zones.SealedVoid(), walk.Ground, doc, RegionFootprint.ReaderOf(doc)),
               .. GoalEdits.Check(doc, zones)];

        var rows = Enumerable.Range(0, zones.Height)
            .Select(iz => string.Concat(Enumerable.Range(0, zones.Width).Select(ix => (char)('0' + zones.Zone[iz * zones.Width + ix])))).ToList();
        await Send.OkAsync(new EditabilityDto(
            new Bounds2dDto(zones.MinX, zones.MinZ, zones.MaxX, zones.MaxZ), zones.Width, zones.Height,
            EditZone.All, EditZone.Colors, zones.Counts, rows, findings, zones.HasY0), ct);
    }
}

/// <summary>The refusal of a walk read over a map that ships its own world.</summary>
internal static class Undrawn
{
    public static Task RefuseAsync(HttpContext http, CancellationToken ct) =>
        Refusals.WriteAsync(http, 404, "no drawn map to walk",
            [new Finding(SketchRules.NothingStored, "the map has no stored sketch layout, so nothing is walked on it")], ct);
}

/// <summary>GET /api/map/{slug}/traversability — spawn↔wool connectivity of a drawn map.</summary>
[Queued]
[Operation(Area.Configure, "Say whether each spawn can walk to each wool")]
public sealed class TraversabilityEndpoint(MapRepository repo, MapReader reader, FeatureData feature, MapArtifactStore artifacts) : EndpointWithoutRequest<TraversabilityDto>
{
    public override void Configure() { Get("/map/{slug}/traversability"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.WithGoalsOfRouteAsync(reader, artifacts, HttpContext, ct) is not ({ } map, { } doc, { } goals)) return;

        if (await feature.WalkAsync(map.Id, doc, ct) is not { } walk) { await Undrawn.RefuseAsync(HttpContext, ct); return; }

        var res = Traversability.Check(doc, RegionFootprint.ReaderOf(doc), walk.Ground, goals);
        await Send.OkAsync(new TraversabilityDto(
            res.Connected, res.ComponentCount, [.. res.Findings], res.HaveLayers,
            res.Points.Select(p => new NavPointDto(p.Point.Kind, p.Point.Name, p.Point.X, p.Point.Z, p.Component)).ToList(),
            res.Isolated.Select(i => new IsolatedPointDto(i.Kind, i.Name, i.For)).ToList()), ct);
    }
}

/// <summary>GET /api/map/{slug}/coverage — where the ground of a drawn map is lived on and where it is dead: the traffic
/// corridors between every pair of waypoints, each waypoint's own ring, the prop-decorated fringe, and the
/// dead patches named with coordinates. <c>?format=png</c> answers the same grid as the coverage picture.</summary>
[Queued]
[Operation(Area.World, "Map where the ground is lived on and where it is dead")]
public sealed class CoverageEndpoint(MapRepository repo, MapReader reader, FeatureData feature) : EndpointWithoutRequest<CoverageDto>
{
    public override void Configure()
    {
        Get("/map/{slug}/coverage");
        Description(b => b.AlsoPng("coverage").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.WithDocOfRouteAsync(reader, HttpContext, ct) is not ({ } map, { } doc)) return;

        if (await CoverageReads.OfAsync(map.Id, doc, feature, ct) is not { } res) { await Undrawn.RefuseAsync(HttpContext, ct); return; }

        // One picture, so the view name has nothing to select and is not read — this is the one PNG route
        // with no view to get wrong.
        if (await PngAnswer.AnsweredAsync(HttpContext, ["coverage"],
                (_, scale) => DebugBoardPng.Render(MeasuredBoards.Coverage(res, map.Slug), DebugView.Full with { CellPixels = 3 * scale }), ct)) return;

        var rows = Enumerable.Range(0, res.Height)
            .Select(iz => string.Concat(Enumerable.Range(0, res.Width)
                .Select(ix => (char)('0' + res.Cells[iz * res.Width + ix])))).ToList();
        // base-36 a digit at a time, so the traffic grid travels the same shape as the class grid
        var traffic = Enumerable.Range(0, res.Height)
            .Select(iz => string.Concat(Enumerable.Range(0, res.Width)
                .Select(ix => TextGrid.Base36(res.Traffic[iz * res.Width + ix])))).ToList();
        await Send.OkAsync(new CoverageDto(
            PostedBounds.Of(ColumnRect.FromSize(res.MinX, res.MinZ, res.Width, res.Height)),
            res.Width, res.Height, GroundCoverage.Classes, GroundCoverage.ClassColors, rows,
            res.GroundCells, res.ReachedCells, res.DecoratedCells, res.DeadCells, res.DeadShare,
            res.DeadPatches.Select(p => new CoveragePatchDto(p.Area, p.CentroidX, p.CentroidZ, p.NearestReachedBlocks)).ToList(),
            res.UnnamedDeadPatches, res.HaveRoutes,
            traffic, res.Journeys, res.Traffic.Length == 0 ? 0 : res.Traffic.Max(),
            res.Markers.Select(marker => new CoverageMarkerDto(
                marker.Kind, marker.X, marker.Z, ObjectiveColors.Css(marker.Kind))).ToList()), ct);
    }
}

/// <summary>GET /api/map/{slug}/kit-reach — can a fresh spawn bridge to each wool of a drawn map with only the
/// placeable blocks its spawn kit grants? (budget-aware traversability).</summary>
[Queued]
[Operation(Area.Configure, "Say whether a fresh spawn can bridge to each wool with its kit")]
public sealed class KitReachEndpoint(MapRepository repo, MapReader reader, FeatureData feature, MapArtifactStore artifacts) : EndpointWithoutRequest<KitReach.Result>
{
    public override void Configure() { Get("/map/{slug}/kit-reach"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.WithGoalsOfRouteAsync(reader, artifacts, HttpContext, ct) is not ({ } map, { } doc, { } goals)) return;

        if (await feature.WalkAsync(map.Id, doc, ct) is not { } walk) { await Undrawn.RefuseAsync(HttpContext, ct); return; }

        var res = KitReach.Check(doc, RegionFootprint.ReaderOf(doc), walk.Ground, goals);
        await Send.OkAsync(res, ct);
    }
}

/// <summary>GET /api/map/{slug}/wool-availability — per declared wool, is it obtainable?</summary>
[Operation(Area.Configure, "Say whether each declared wool can be obtained")]
public sealed class WoolAvailabilityEndpoint(MapRepository repo, MapReader reader, FeatureData feature) : EndpointWithoutRequest<WoolAvailabilityResponseDto>
{
    public override void Configure() { Get("/map/{slug}/wool-availability"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.WithDocOfRouteAsync(reader, HttpContext, ct) is not ({ } map, { } doc)) return;

        var have = await feature.HasScanAsync(map.Id, ct);
        var sources = await feature.WoolSourcesAsync(map.Id, doc, ct);
        var wools = WoolSources.CheckAvailability(doc, RegionFootprint.ReaderOf(doc), sources, await feature.RegionFrameAsync(map.Id, doc, ct));
        await Send.OkAsync(new WoolAvailabilityResponseDto(
            [.. wools.Select(e => new WoolAvailabilityDto(e.WoolId, e.Color, e.Obtainable, e.Repeatable, e.OneTime, e.SourceTypes))],
            [.. wools.Select(e => e.Finding).OfType<Finding>()], have), ct);
    }
}

/// <summary>POST /api/map/{slug}/wool-sources — wool colours found inside a drawn rectangle
/// (body: <c>{ bounds: { min_x, min_z, max_x, max_z } }</c>).</summary>
[Operation(Area.Configure, "Find the wool colours inside a drawn rectangle")]
public sealed class WoolSourcesInRegionEndpoint(MapRepository repo, MapReader reader, FeatureData feature) : EndpointWithoutRequest<WoolSourcesResponseDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/wool-sources");
        Description(b => b.Accepts<WoolSearchRequest>("application/json").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.WithDocOfRouteAsync(reader, HttpContext, ct) is not ({ } map, { } doc)) return;

        var (kind, bounds) = await PostedBounds.ReadAsync(HttpContext, ct);
        if (bounds is null)
        {
            // Naming the four fields alone read as though they were the body; they are nested, and a caller
            // posting them flat got this same sentence back and no way to tell the two apart.
            await Refusals.UnreadableAsync(HttpContext, "no rectangle given",
                $"the request's body states no `bounds` holding the corners {PostedBounds.Corners}"
                + (kind == PostedBoundsKind.Incomplete ? ", and the corners it states are short of one" : ""),
                ct, field: "bounds");
            return;
        }

        var have = await feature.HasScanAsync(map.Id, ct);
        var sources = await feature.WoolSourcesAsync(map.Id, doc, ct);
        var colors = WoolSources.SourcesInRegion(doc, RegionFootprint.ReaderOf(doc), sources,
                new Rectangle(bounds.MinX, bounds.MinZ, bounds.MaxX, bounds.MaxZ), await feature.RegionFrameAsync(map.Id, doc, ct))
            .Select(c => new WoolColorSummaryDto(c.Color, c.Total, c.SourceTypes, c.Repeatable, c.OneTime,
                c.Sources.Select(s => new WoolSourceDto(s.Type, s.Color, s.X, s.Y, s.Z, s.Count)).ToList())).ToList();
        await Send.OkAsync(new WoolSourcesResponseDto(colors, have), ct);
    }
}

/// <summary>GET /api/map/{slug}/wool-suggestions — wool colours in the world not yet declared as objectives.</summary>
[Operation(Area.Configure, "List wool colours in the world that no objective declares")]
public sealed class WoolSuggestionsEndpoint(MapRepository repo, MapReader reader, FeatureData feature) : EndpointWithoutRequest<WoolSuggestionsResponseDto>
{
    public override void Configure() { Get("/map/{slug}/wool-suggestions"); Description(b => b.Refuses(404)); }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.WithDocOfRouteAsync(reader, HttpContext, ct) is not ({ } map, { } doc)) return;

        var have = await feature.HasScanAsync(map.Id, ct);
        var sources = await feature.WoolSourcesAsync(map.Id, doc, ct);
        var suggestions = WoolSources.SuggestWools(doc, RegionFootprint.ReaderOf(doc), sources, await feature.RegionFrameAsync(map.Id, doc, ct))
            .Select(s => new WoolSuggestionDto(s.Color, s.Total, s.SourceTypes)).ToList();
        await Send.OkAsync(new WoolSuggestionsResponseDto(suggestions, have), ct);
    }
}

/// <summary>POST /api/map/{slug}/resources — iron/gold/diamond blocks (optionally in a drawn rect,
/// body <c>{ bounds?: { min_x, min_z, max_x, max_z } }</c>) + how many a &lt;renewable&gt; already covers.</summary>
[Operation(Area.Configure, "Find the ore blocks, optionally inside a drawn rectangle")]
public sealed class ResourcesInRegionEndpoint(MapRepository repo, MapReader reader, FeatureData feature) : EndpointWithoutRequest<ResourceSourcesResponseDto>
{
    public override void Configure()
    {
        Post("/map/{slug}/resources");
        Description(b => b.Accepts<ResourceSearchRequest>("application/json").Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (await repo.WithDocOfRouteAsync(reader, HttpContext, ct) is not ({ } map, { } doc)) return;

        var (kind, box) = await PostedBounds.ReadAsync(HttpContext, ct);
        if (kind == PostedBoundsKind.Incomplete)
        {
            // Here bounds is optional — omitting it reads the whole map — so this fires only for one
            // that is present and short of a corner, which is a different fault from the one above.
            await Refusals.UnreadableAsync(HttpContext, "rectangle missing a corner",
                $"the request's `bounds` is short of one of the corners {PostedBounds.Corners}", ct, field: "bounds");
            return;
        }
        Rectangle? bounds = box is null ? null : new Rectangle(box.MinX, box.MinZ, box.MaxX, box.MaxZ);

        var have = await feature.HasScanAsync(map.Id, ct);
        var blocks = await feature.ResourceBlocksAsync(map.Id, ct);
        var resources = ResourceSources.ResourcesInRegion(doc, RegionFootprint.ReaderOf(doc), blocks, bounds, await feature.RegionFrameAsync(map.Id, doc, ct))
            .Select(r => new ResourceTypeSummaryDto(r.Type, r.Total, r.Renewable, r.AllRenewable,
                r.Sources.Select(s => new ResourceBlockDto(s.Type, s.X, s.Y, s.Z)).ToList())).ToList();
        await Send.OkAsync(new ResourceSourcesResponseDto(resources, have), ct);
    }
}
