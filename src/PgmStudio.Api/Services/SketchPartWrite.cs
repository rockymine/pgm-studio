using PgmStudio.Export;
using System.Text;
using Microsoft.AspNetCore.Http;
using PgmStudio.Data.Map;
using PgmStudio.Api.Endpoints;
using PgmStudio.Data.Schema;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Api.Services;

/// <summary>Stores a layout one part of which was edited, under the checks of a write of the whole layout.</summary>
public static class SketchPartWrite
{
    public static async Task<PartWritten> StoreAsync(
        HttpContext http, MapArtifactStore artifacts, long mapId, string layoutJson, string id,
        CancellationToken ct)
    {
        // The document reading, not the ground one: the span-derived rules walk every column of the board's
        // extent, and a write that moves one vertex would pay a whole rasterize for them. Both gates take the
        // same word, so neither can be reading a different board from the other. What is left out is named on
        // the answer, and `GET /map/{slug}/findings` is where a caller asks for it.
        var findings = MaterialCheck.Check(layoutJson, LayoutReading.Document);
        if (findings.Refuses) return new(null, id, findings);
        Complaints.Add(http, findings);

        var layout = SketchLayout.Stated(layoutJson);
        Complaints.Unread(http, layoutJson, layout);
        Complaints.UnreadParts(http, layoutJson);
        Complaints.Add(http, SketchLayoutCheck.Check(layout, LayoutReading.Document).AsComplaints());
        Complaints.NotAsked(http, Finding.NotAsked(
            "a write of one part does not ask the rules that read the ground the layout draws; ask GET /api/map/{slug}/findings",
            SketchLayoutCheck.GroundRules.Select(RuleNames.NameOf)));

        var written = await DocumentWrite.StoreAsync(artifacts, mapId, ArtifactKind.SketchLayoutJson,
            "sketch layout", Encoding.UTF8.GetBytes(ProjectedLayout.Stored(layoutJson)), Revisions.Expected(http), ct);

        return written.Refusal is { } refusal
            ? new(null, id, Findings.None, refusal)
            : new(written.Revision, id, Findings.None);
    }

    /// <summary>Whether the write was refused — the refusal is on the wire when it answers true, and the
    /// layout's new revision is on the response when it answers false. The one place a partial write's two
    /// failure registers are decided, so no two routes can disagree about what one looks like.</summary>
    public static async Task<bool> RefusedAsync(HttpContext http, PartWritten written, CancellationToken ct)
    {
        if (written.Refusal is { } refusal) { await Refusals.WriteAsync(http, refusal, ct); return true; }
        if (written.Findings.Refuses)
            return await Refusals.StopAsync(http, 400, "invalid style or theme", written.Findings, ct);

        Revisions.Answer(http, written.Revision!.Value);
        return false;
    }

    /// <summary>The stored layout as text with the play rooms drawn in, or null where the map carries none.</summary>
    public static async Task<string?> LayoutOf(MapArtifactStore artifacts, long mapId, CancellationToken ct)
    {
        var data = await artifacts.LoadLayoutAsync(mapId, ct);
        return data is null ? null : Encoding.UTF8.GetString(data);
    }
}

/// <summary>The outcome of storing an edited layout: the layout's new revision, the id of the part that was
/// edited, and whatever refused it. <see cref="Revision"/> is null exactly when nothing was stored.</summary>
public readonly record struct PartWritten(
    long? Revision, string Id, Findings Findings, Refusal? Refusal = null);
