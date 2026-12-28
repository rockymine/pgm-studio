using PgmStudio.Import;
using System.IO.Compression;
using System.Text.Json;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using PgmStudio.Api.Access;
using PgmStudio.Api.Http;
using PgmStudio.Api.Services;
using PgmStudio.Data.Map;
using PgmStudio.Build.Builder;
using PgmStudio.Export;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>GET /api/map/{slug}/stages?stages=shapes,modifier:hill,paint: a ZIP of one world with the map after each, side by side.</summary>
[Queued]
[CostlyRead]
[Operation(Area.World, "Show the map after each named stage of its build, side by side")]
public sealed class MapStagesEndpoint(MapRepository repo, MapReader reader, MapArtifactStore artifacts)
    : EndpointWithoutRequest
{
    public override void Configure()
    {
        Get("/map/{slug}/stages");
        Description(b => b.Produces(200, typeof(byte[]), "application/zip").Refuses(400, 404, 422).Reads(
            new QueryWord("stages", "The stages to show the map after, comma-separated, in the order they stand along x: "
                + "a stage (`ground`, `game pieces`, `paint`, `caves`, `fluids`, `populate`), one carve (`carve:<id>`), or a move of the ground "
                + "(`shapes`, `shape:<id>`, `modifier:<id>`, `fix:<name>`). A name the map does not have is refused, and so is a stage the build ended before.", Required: true),
            new QueryWord("wool", "Paint each copy's ground in one wool per kind of move that laid it: shapes white, "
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
                [new Finding(PgmStudio.Vocabulary.SketchRules.NothingStored, "the map has no stored sketch layout")], ct);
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

        foreach (var stage in stages)
            if (WorldReads.NoSuchStage(documents, stage, "stages") is { } noStage)
            {
                await Refusals.WriteAsync(HttpContext, noStage, ct);
                return;
            }

        var built = WorldReads.World(documents);
        if (WorldReads.NotReached(built, stages, "stages") is { } notReached)
        {
            await Refusals.WriteAsync(HttpContext, notReached, ct);
            return;
        }
        var staged = StagedWorld.SideBySide(built, documents.LayoutJson, stages, Query<bool?>("wool", isRequired: false) ?? false);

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
