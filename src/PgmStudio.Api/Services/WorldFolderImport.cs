using Microsoft.Extensions.Logging;
using PgmStudio.Contracts;
using PgmStudio.Data.Features;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Api.Endpoints;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>What importing a world folder came to: a refusal, or the map that now exists and what was read
/// out of its region files.</summary>
public sealed record WorldImported(Refusal? Refusal, WorldScanDto? Scan = null)
{
    /// <summary>An import refused by one finding, on <paramref name="field"/> of the request where it names one.</summary>
    public static WorldImported Refused(int status, string error, string rule, string message, string? field) =>
        new(Refusal.At(status, error, new Finding(rule, message, Field: field)));
}

/// <summary>A new map at the Configure stage, scanned from a world folder under the imports root in one write.</summary>
public static class WorldFolderImport
{
    public static async Task<WorldImported> FromAsync(
        MapRepository repo, WorldFeatureWriter writer, PgmDb db, ImportPolicy policy, ILogger logger,
        string folder, string? statedSlug, MapOriginator? originator, CancellationToken ct)
    {
        folder = folder.Trim();
        // A candidate folder is a single path segment under the imports root — anything that could escape it
        // is refused before it is joined onto the root.
        if (folder.Length == 0 || folder.Contains('/') || folder.Contains('\\') || folder.Contains(".."))
            return WorldImported.Refused(400, "invalid folder", RequestRules.Unreadable,
                $"the request's `folder` is '{folder}', not one path segment under the imports root", "folder");

        var worldDir = Path.Combine(policy.Root, folder);
        var regionDir = Path.Combine(worldDir, "region");
        if (!Directory.Exists(regionDir))
            return WorldImported.Refused(404, "no such world folder", RequestRules.NoSuchSubject,
                $"world folder '{folder}' is not under the imports root, or has no `region` folder", "folder");

        if (File.Exists(Path.Combine(worldDir, "map.xml")))
            return WorldImported.Refused(422, "not a new-map candidate", ImportRules.AlreadyAMap,
                $"world folder '{folder}' has a map.xml", "folder");

        if (!Directory.EnumerateFiles(regionDir, "*.mca").Any())
            return WorldImported.Refused(422, "nothing to import", ImportRules.NoRegions,
                $"world folder '{folder}' has a `region` folder with no region file", "folder");

        var slug = Slugs.OfFolder(statedSlug ?? folder);
        if (slug.Length == 0)
            return WorldImported.Refused(400, "no slug given", RequestRules.Unreadable,
                "neither the request's `slug` nor its `folder` leaves anything a slug can be made of", "slug");

        if (await repo.GetBySlugAsync(slug, ct) is not null)
            return WorldImported.Refused(409, "slug already taken", RequestRules.Taken,
                $"map '{slug}' already exists", "slug");

        try
        {
            var counts = await db.InOneWriteAsync(async () =>
            {
                var mapId = await MapOrigin.AtAsync(repo, slug, slug, MapProgress.Configure, originator);
                return await writer.WriteAsync(mapId, regionDir, ct);
            }, keeps: _ => true, ct);
            return new(null, WorldScans.Of(slug, counts));
        }
        catch (Exception fault)
        {
            logger.LogError(fault, "import-folder failed for {Slug}", slug);
            return WorldImported.Refused(500, "import failed", RequestRules.Unhandled,
                $"the import of world folder '{folder}' failed, and what it had written was rolled back", field: null);
        }
    }
}
