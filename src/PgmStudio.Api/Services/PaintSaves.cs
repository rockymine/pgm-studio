using System.Text.Json;
using PgmStudio.Api.Endpoints;
using PgmStudio.Build.Reading;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>Reads the paint rules a request states for a theme or for a house.</summary>
internal static class PaintSaves
{
    /// <summary>The rules, with what is wrong with them.</summary>
    /// <param name="stated">The list as posted.</param>
    /// <param name="check">What such a list is held to.</param>
    public static (IReadOnlyList<PaintRuleJson>? Paint, Findings Findings) Read(JsonElement stated, Func<IReadOnlyList<PaintRuleJson>, Findings> check)
    {
        if (stated.ValueKind != JsonValueKind.Array)
            return (null, Findings.Of(new Finding(RequestRules.Unreadable, "`paint` is not a list of paint rules", Field: "paint")));
        try
        {
            var paint = stated.Deserialize<List<PaintRuleJson>>()!;
            return (paint, check(paint));
        }
        catch (JsonException fault) { return (null, Findings.Of(JsonFaults.Said(RequestRules.Unreadable, fault, "paint"))); }
    }

    /// <summary>The rules a request states, or null when it is refused.</summary>
    /// <param name="http">The request.</param>
    /// <param name="req">Its body.</param>
    /// <param name="self">The replaced row, or null for a new entry.</param>
    /// <param name="held">The rows of its list.</param>
    /// <param name="check">What such a list is held to.</param>
    /// <param name="ct">Stops the reads.</param>
    public static async Task<IReadOnlyList<PaintRuleJson>?> ReadAsync(HttpContext http, PaintSaveRequest req, long? self,
        IEnumerable<(long Id, string Name)> held, Func<IReadOnlyList<PaintRuleJson>, Findings> check, CancellationToken ct)
    {
        if (await LibraryNaming.RefusedAsync(http, req.Name, self, held, ct)) return null;
        var (paint, faults) = Read(req.Paint, check);
        return await Refusals.StopAsync(http, 400, "invalid paint", faults, ct) ? null : paint;
    }
}
