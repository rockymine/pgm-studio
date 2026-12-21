using PgmStudio.Import;
using System.IO.Compression;
using System.Text.Json;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using PgmStudio.Api.Access;
using PgmStudio.Api.Http;
using PgmStudio.Api.Services;
using PgmStudio.Data.Map;
using PgmStudio.Export;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Api.Endpoints;

/// <summary>
/// GET /api/map/{slug}/stages?stages=shapes,modifier hill,rooms — the map built at each of the stages named, the
/// copies standing side by side along x in one world, each signed with its stage at its south edge
/// (<see cref="StagedWorld"/>). A ZIP of the world folder: <c>level.dat</c>, <c>region/*.mca</c> and
/// <c>stages.json</c>, naming each copy's stage and how far along x it stands. No map is played on it; it is a
/// world to walk, so what each step of the build changed is seen in place. A stage is named as the build record
/// names it: <c>shapes</c>, <c>shape &lt;id&gt;</c>, <c>modifier &lt;id&gt;</c>, <c>ground</c>, <c>structures</c>, <c>gameplay</c>,
/// <c>markers</c>, <c>paint</c>, each <c>carve &lt;id&gt;</c>, <c>spawner pads</c>, <c>props</c>, <c>snow</c>, <c>score boxes</c>, <c>observer</c>.
/// <c>wool=true</c> paints each copy's ground by the stage that laid it (<see cref="StageWool"/>). 404 for a map with
/// no stored sketch layout; 400 for a stage the map does not have.
/// </summary>
[Queued]
[CostlyRead]
[Operation(Area.World, "Build the map at each named stage, side by side")]
public sealed class MapStagesEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/stages");
        Description(b => b.Produces(200, typeof(byte[]), "application/zip").Refuses(404).Reads(
            new QueryWord("stages", "The stages to build the map at, comma-separated, in the order they stand along x: "
                + "`shapes`, `shape <id>`, `modifier <id>`, `ground`, `structures`, `gameplay`, `markers`, `paint`, each `carve <id>`, `spawner pads`, "
                + "`props`, `snow`, `score boxes`, `observer`. `GET …/record` lists the stages a map has.", Required: true),
            new QueryWord("wool", "Paint each copy's ground in one wool per kind of stage that laid it: shapes white, "
                + "mesh lime, loft orange, crest red, road light grey, cliff black, place yellow, override magenta, "
                + "modifier purple, fix pink, room cyan, enclosure brown.", Value: QueryValue.Flag)));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var slug = Route<string>("slug")!;
        if (await repo.OfRouteAsync(HttpContext, ct) is not { } map) return;

        var documents = await WorldReads.DocumentsAsync(map, reader, artifacts, ct);
        if (documents is null)
        {
            await Refusals.WriteAsync(HttpContext, 404, "no world to read",
                [new Finding(PgmStudio.Build.Sketch.SketchRules.NothingStored, "the map has no stored sketch layout")], ct);
            return;
        }

        var stages = (Query<string?>("stages", isRequired: false) ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (stages.Length == 0)
        {
            await Refusals.WriteAsync(HttpContext, 400, "no stages named",
                [new Finding(RequestRules.Unreadable, "`stages` names no stage", Field: "stages")], ct);
            return;
        }

        StagedWorld.Staged staged;
        var wool = Query<bool?>("wool", isRequired: false) ?? false;
        try { staged = StagedWorld.SideBySide(documents.LayoutJson, documents.Intent, stages, documents.PlacesJson, wool); }
        catch (ArgumentException fault)
        {
            await Refusals.WriteAsync(HttpContext, 400, "no such stage",
                [new Finding(RequestRules.Unreadable, fault.Message, Field: "stages")], ct);
            return;
        }

        var tmp = Path.Combine(Path.GetTempPath(), "stages_" + Guid.NewGuid().ToString("N"));
        try
        {
            WorldFolder.WriteWorld(tmp, $"{slug} stages", staged.World, (staged.SpawnX, staged.SpawnY, staged.SpawnZ),
                                   DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            using var zip = new MemoryStream();
            using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
            {
                archive.CreateEntryFromFile(Path.Combine(tmp, "level.dat"), "level.dat");
                foreach (var mca in Directory.GetFiles(Path.Combine(tmp, "region"), "*.mca"))
                    archive.CreateEntryFromFile(mca, $"region/{Path.GetFileName(mca)}");
                using var listing = archive.CreateEntry("stages.json").Open();
                JsonSerializer.Serialize(listing, staged.Copies.Select(copy => new { stage = copy.Stage, offsetX = copy.OffsetX }));
            }
            HttpContext.Response.ContentType = "application/zip";
            HttpContext.Response.Headers.ContentDisposition = ContentDispositionHeader.Attachment($"{slug}-stages.zip");
            await HttpContext.Response.Body.WriteAsync(zip.ToArray(), ct);
        }
        finally
        {
            if (Directory.Exists(tmp)) Directory.Delete(tmp, recursive: true);
        }
    }
}
