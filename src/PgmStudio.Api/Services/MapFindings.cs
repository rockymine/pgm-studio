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
        .. Checks.Gates()
            .Select(entry => Finding.NotAsked(
                $"{string.Join(", ", entry.Gates)}: {Reads(entry.Station)}; ask GET /api/map/{{slug}}/preflight", entry.Gates)),
        Finding.NotAsked("the build: which props it cannot seat, and what its ground cuts, is known once the layout is built; ask GET /api/map/{slug}/preflight", "the build"),
    ];

    /// <summary>What a station reads that a stored document does not hold.</summary>
    private static string Reads(CheckStation station) => station switch
    {
        CheckStation.Xml => "each a check of the map document the export composes, with the intent the build resolved projected onto it",
        CheckStation.Walk => "each a check of the walk over the world the export writes, which does not exist until the layout is built",
        _ => throw new ArgumentOutOfRangeException(nameof(station), station, "a station a read asks"),
    };
}
