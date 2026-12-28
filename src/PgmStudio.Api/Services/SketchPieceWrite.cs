using PgmStudio.Export.Authors;
using System.Text.Json;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using PgmStudio.Api.Endpoints;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Build.Reading;

namespace PgmStudio.Api.Services;

/// <summary>
/// The body every write to one placement shares: read the map, read its dressing, apply the edit, gate the
/// layout the edit produced and store it. A route differs only in which edit it runs, so that is all each of
/// them hands over, and the body it is read from is that route's own to read and refuse.
/// </summary>
internal static class SketchPieceWrite
{
    public static async Task<PieceWriteOutcome> RunAsync(
        MapRepository repo, MapArtifactStore artifacts, HttpContext http,
        CancellationToken ct, Func<DressingDoc, DressingEditResult> edit)
    {
        if (await repo.OfRouteAsync(http, ct) is not { } map) return PieceWriteOutcome.Answered;

        var layoutJson = await SketchPartWrite.LayoutOf(artifacts, map.Id, ct);
        DressingDoc doc;
        try { doc = SketchDressingWrite.Read(layoutJson); }
        catch (Exception fault) when (fault is JsonException or DressingParseException)
        {
            await Refusals.UnreadableAsync(http, "unreadable decoration", fault, ct);
            return PieceWriteOutcome.Answered;
        }

        DressingEditResult result;
        try { result = edit(doc); }
        // The reader's own finding, naming the placement and the field: the refusal the export gives the same
        // placement, so the two cannot disagree about a key the registry does not hold.
        catch (DressingParseException fault)
        {
            await Refusals.WriteAsync(http, 400, "malformed piece", [fault.Finding], ct);
            return PieceWriteOutcome.Answered;
        }
        if (!result.Applied) return PieceWriteOutcome.Missing;

        var written = await SketchPartWrite.StoreAsync(
            http, artifacts, map.Id, SketchDressingWrite.With(layoutJson, result.Doc!), result.Id, ct);

        return await SketchPartWrite.RefusedAsync(http, written, ct)
            ? PieceWriteOutcome.Answered
            : PieceWriteOutcome.Wrote(written.Id);
    }

    /// <summary>The request body, where it states one placement, or null once the refusal for a body that
    /// states none is on the wire. The edit reads it against the document it joins, since a <c>style</c> key
    /// means what that document's registry holds under it.</summary>
    public static async Task<string?> PieceBodyAsync(HttpContext http, CancellationToken ct)
    {
        var body = await RawBody.ReadAsync(http, ct);
        if (SketchDressingWrite.StatesPlacement(body)) return body;
        await Refusals.UnreadableAsync(http, "malformed piece",
            $"the request's body states no `kind` that is one of {string.Join(", ", PlacedPiece.Kinds)}", ct, field: "kind");
        return null;
    }
}

/// <summary>What the shared body did, so the endpoint that owns the route sends its own response — the shape
/// <c>MapEdit</c> already answers in. <see cref="IsAnswered"/> means a refusal is already on the wire and the
/// endpoint has nothing left to say.</summary>
internal readonly record struct PieceWriteOutcome(bool IsAnswered, bool IsMissing, string Id)
{
    public static PieceWriteOutcome Answered => new(true, false, "");
    public static PieceWriteOutcome Missing => new(false, true, "");
    public static PieceWriteOutcome Wrote(string id) => new(false, false, id);
}
