using PgmStudio.Import;
using System.Text;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Export;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Analysis.Playability;

namespace PgmStudio.Api.Services;

/// <summary>
/// Asks a stored map everything its documents can answer, and names every check left unasked as it reads the built world.
/// </summary>
public static class MapFindings
{
    /// <summary>The findings of <paramref name="map"/> that <paramref name="filter"/> asks for, every one where it is null.</summary>
    public static async Task<MapFindingsDto> OfAsync(
        MapArtifactStore artifacts, MapRow map, CancellationToken ct, FindingFilter? filter = null)
    {
        var documents = await MapDocumentsLoad.OfAsync(artifacts, map.Id, ct);
        List<Finding> found = [.. DocumentCheck.Play(documents), .. DocumentCheck.Statements(documents)];
        return new MapFindingsDto(map.Progress, (filter ?? new FindingFilter()).Of(found), Unasked, found.Any(finding => finding.Refuses));
    }

    private static readonly Finding[] Unasked =
    [
        Finding.NotAsked("the map file: it is written from the built map; ask GET /api/map/{slug}/preflight", ExportAnswer.OfFile),
        Finding.NotAsked("the build: which pieces it cannot seat, and what its ground cuts, is known once the layout is built; ask GET /api/map/{slug}/preflight", ExportAnswer.OfBuild),
        Finding.NotAsked("the built map: a walk listed here was measured on the drawing, where all ground is flat, and hills, stairs and modifiers change it; GET /api/map/{slug}/preflight builds the map and lists what it still fails", ExportAnswer.OfMap),
    ];
}
