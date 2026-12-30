using PgmStudio.Build.Reading;

namespace PgmStudio.Api.Endpoints;

/// <summary>A stored map whose pieces do not build is answered 422 by every read that builds its world, as a
/// posted sketch is.</summary>
internal static class UnbuildableDressing
{
    public static async Task RefuseAsync(HttpContext http, RequestDelegate next)
    {
        try { await next(http); }
        catch (DressingParseException fault) when (!http.Response.HasStarted)
        {
            http.Response.Headers.Remove("ETag");
            await Refusals.WriteAsync(http, 422, "decoration document invalid", [fault.Finding], http.RequestAborted);
        }
    }
}
