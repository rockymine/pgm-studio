using System.Text;
using PgmStudio.Contracts;
using PgmStudio.Domain;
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
/// Asking a stored map everything that can be asked of it without building anything.
///
/// <para><b>Every other gate is reached through the step it lives behind</b>, so a fault authored at one step
/// is heard at another: a plan whose objectives cannot be placed is heard at the compile, a layout that
/// rasterizes to nothing at the finish. A driver's loop is then <em>act and hope the next call mentions
/// it</em>. This is what turns that into <em>act, then ask</em>.</para>
///
/// <para><b>It calls the gates rather than restating them.</b> A summary that re-implemented one would be a
/// second copy free to disagree with the gate the route actually runs, which is the whole failure this is
/// meant to remove — so every finding here comes from the same method the step itself calls.</para>
///
/// <para><b>A read does not pay for a build.</b> Every station but the Document station reads what a build makes,
/// which is seconds of work this would spend on every call, and those stations are asked where the build is paid
/// for. So that a silent list is not read as nothing wrong, every gate they register is named in <c>unasked</c>
/// with the route that asks it.</para>
///
/// <para><b>Which documents the map holds decides how much can be answered</b>, and the progress only follows
/// from that: the intent answers for the play pieces, and the sketch for the ground. A plan stored with a map is
/// history and is asked nothing.</para>
/// </summary>
public static class MapFindings
{
    public static async Task<MapFindingsDto> OfAsync(
        MapArtifactStore artifacts, FeatureData feature, MapReader reader, MapRow map, CancellationToken ct)
    {
        // Every check of the stored documents (Checks, CheckStation.Document): the play pieces of the intent, the
        // board's play rules the export refuses on, the rooms, the measures, the materials and the finish.
        var findings = Checks.Run(CheckStation.Document, await MapDocumentsLoad.OfAsync(artifacts, map.Id, ct));
        return new MapFindingsDto(map.Progress, [.. findings], Unasked);
    }

    /// <summary>The gates a read cannot reach: every gate registered at a station other than the Document station,
    /// each with what its station reads and the route that asks it, and the build's own declines.</summary>
    private static readonly UnaskedGate[] Unasked =
    [
        .. Checks.Gates()
            .Where(entry => entry.Station != CheckStation.Document)
            .SelectMany(entry => entry.Gates.Select(gate => new UnaskedGate(gate, Reads(entry.Station), "GET /api/map/{slug}/export"))),
        new("dressing",
            "what the dressing pass could not seat is decided while it seats things, and is answered as "
            + "declines on the build that ran",
            "GET /api/map/{slug}/export"),
    ];

    /// <summary>What a station reads that a stored document does not hold.</summary>
    private static string Reads(CheckStation station) => station switch
    {
        CheckStation.Ground => "a check of the ground after a step of its making, which does not exist until the layout is built",
        CheckStation.World => "a check of the world the build writes, which does not exist until the layout is built",
        CheckStation.Xml => "a check of the map document the export composes, with the intent the build resolved projected onto it",
        CheckStation.Walk => "a check of the walk over the world the export writes, which does not exist until the layout is built",
        _ => throw new ArgumentOutOfRangeException(nameof(station), station, "a station a read asks"),
    };
}
