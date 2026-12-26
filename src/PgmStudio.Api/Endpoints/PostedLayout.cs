using System.Text.Json;
using PgmStudio.Build.Reading;
using PgmStudio.Contracts;

namespace PgmStudio.Api.Endpoints;

/// <summary>A layout that arrives in a request, checked and built, or refused in the answer.</summary>
internal static class PostedLayout
{
    /// <summary>What the layout check says, added to the complaints. False when the layout is no JSON, which is
    /// answered.</summary>
    public static async Task<bool> CheckAsync(HttpContext http, string layoutJson, CancellationToken ct)
    {
        try { Complaints.Add(http, SketchLayoutCheck.Check(layoutJson).AsComplaints()); }
        catch (JsonException fault)
        {
            await Refusals.UnreadableAsync(http, "invalid layout", fault, ct);
            return false;
        }
        return true;
    }

    /// <summary>What <paramref name="build"/> makes, or null when the layout does not build, which is answered:
    /// a dressing document by its finding, as the export refuses it.</summary>
    public static async Task<T?> BuildAsync<T>(HttpContext http, Func<T> build, CancellationToken ct) where T : class
    {
        try { return build(); }
        catch (DressingParseException fault)
        { await Refusals.WriteAsync(http, 422, "decoration document invalid", [fault.Finding], ct); }
        catch (Exception fault) when (fault is JsonException or ArgumentException
                                          or InvalidOperationException or FormatException
                                          or OverflowException or KeyNotFoundException)
        { await Refusals.UnreadableAsync(http, "could not build layout", fault, ct); }
        return null;
    }
}
