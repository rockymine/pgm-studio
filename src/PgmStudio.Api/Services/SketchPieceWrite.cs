using PgmStudio.Export.Authors;
using System.Text.Json;
using FastEndpoints;
using Microsoft.AspNetCore.Http;
using PgmStudio.Api.Endpoints;
using PgmStudio.Contracts;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Intent;
using PgmStudio.Build.Reading;

namespace PgmStudio.Api.Services;

/// <summary>Reads the dressing, applies one edit, gates the layout and stores it.</summary>
internal static class SketchPieceWrite
{
    public static async Task<PieceWriteOutcome> RunAsync(
        MapRepository repo, MapArtifactStore artifacts, HttpContext http,
        CancellationToken ct, Func<DressingDoc, DressingEditResult> edit, bool places = true)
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
        catch (DressingParseException fault)
        {
            await Refusals.WriteAsync(http, 400, "malformed piece", [fault.Finding], ct);
            return PieceWriteOutcome.Answered;
        }
        if (!result.Applied) return PieceWriteOutcome.Missing;

        var edited = SketchDressingWrite.With(layoutJson, result.Doc!);
        if (places)
        {
            var named = StoredPieces.Check(edited, await artifacts.LoadJsonOrEmptyAsync<MapIntent>(map.Id, ArtifactKind.MapIntentJson, ct),
                piece => piece.Id == result.Id);
            if (named.Refused is { } unnamed)
            {
                await Refusals.WriteAsync(http, 400, "malformed piece", [unnamed.Finding], ct);
                return PieceWriteOutcome.Answered;
            }
            Complaints.Add(http, named.Kept);
        }

        var written = await SketchPartWrite.StoreAsync(http, artifacts, map.Id, edited, result.Id, ct);

        return await SketchPartWrite.RefusedAsync(http, written, ct)
            ? PieceWriteOutcome.Answered
            : PieceWriteOutcome.Wrote(written.Id);
    }

    /// <summary>The request body where it states one piece, or null once it has been refused.</summary>
    public static async Task<string?> PieceBodyAsync(HttpContext http, CancellationToken ct)
    {
        var body = await RawBody.ReadAsync(http, ct);
        if (SketchDressingWrite.StatesPlacement(body)) return body;
        await Refusals.UnreadableAsync(http, "malformed piece",
            $"the request's body states no `kind` that is one of {string.Join(", ", PlacedPiece.Kinds)}", ct, field: "kind");
        return null;
    }
}

/// <summary>What the write did; <see cref="IsAnswered"/> says a refusal is already sent.</summary>
internal readonly record struct PieceWriteOutcome(bool IsAnswered, bool IsMissing, string Id)
{
    public static PieceWriteOutcome Answered => new(true, false, "");
    public static PieceWriteOutcome Missing => new(false, true, "");
    public static PieceWriteOutcome Wrote(string id) => new(false, false, id);
}
