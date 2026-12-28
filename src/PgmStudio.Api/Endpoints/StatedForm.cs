using System.Text.Json;
using NSwag.Generation;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Refuses a posted JSON body that differs from the form its route publishes, naming every place.</summary>
internal static class StatedForm
{
    private static readonly SemaphoreSlim Loading = new(1, 1);
    private static BodyForm? _forms;

    /// <summary>The forms of the running studio's own routes, read once from its API document.</summary>
    internal static async Task<BodyForm> FormsAsync(IServiceProvider services, CancellationToken ct)
    {
        if (_forms is { } held) return held;
        await Loading.WaitAsync(ct);
        try
        {
            return _forms ??= BodyForm.Of((await services.GetRequiredService<IOpenApiDocumentGenerator>().GenerateAsync("v1")).ToJson());
        }
        finally { Loading.Release(); }
    }

    /// <summary>Answers a differing body with one finding for each place; everything else goes on unread.</summary>
    public static async Task RefuseAsync(HttpContext http, RequestDelegate next)
    {
        if (!http.Request.Path.StartsWithSegments("/api") || http.GetEndpoint() is not RouteEndpoint endpoint
            || http.Request.ContentType?.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase) == true)
        {
            await next(http);
            return;
        }

        var key = BodyForm.Key(http.Request.Method, endpoint.RoutePattern.RawText ?? "");
        var forms = await FormsAsync(http.RequestServices, http.RequestAborted);
        if (!forms.Declares(key)) { await next(http); return; }

        http.Request.EnableBuffering(bufferThreshold: 16 << 20);
        using var copy = new MemoryStream();
        await http.Request.Body.CopyToAsync(copy, http.RequestAborted);
        http.Request.Body.Position = 0;

        var faults = Read(forms, key, copy.GetBuffer().AsMemory(0, (int)copy.Length), HttpMethods.IsPatch(http.Request.Method));
        if (faults.Count == 0) { await next(http); return; }

        await Refusals.WriteAsync(http, 400, Refusals.Unbound, faults, http.RequestAborted);
    }

    /// <summary>What a body that reads as JSON gets wrong; a body that does not is left to the route's reader.</summary>
    private static IReadOnlyList<Finding> Read(BodyForm forms, string key, ReadOnlyMemory<byte> body, bool patch)
    {
        try
        {
            using var document = JsonDocument.Parse(body, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return forms.Faults(key, document.RootElement, patch);
        }
        catch (JsonException) { return []; }
    }
}
