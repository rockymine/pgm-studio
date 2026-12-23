using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing.Template;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Refuses a request under <c>/api</c> that no route takes: 404 where no route has its path, 405 where one
/// has the path and not the verb, 415 where the route takes another content type.</summary>
internal static class UnroutedRequest
{
    private const string Root = "/api/";

    public static void Map(WebApplication app) =>
        app.MapFallback(Root + "{**rest}", AnswerAsync).ExcludeFromDescription();

    private static Task AnswerAsync(HttpContext http)
    {
        var (path, verb) = (http.Request.Path, http.Request.Method);
        var routes = RoutesAt(http).ToList();
        if (routes.Count == 0)
            return Refusals.WriteAsync(http, 404, "no such address",
                [new Finding(RequestRules.NoSuchAddress, $"the address '{path}' does not exist")], http.RequestAborted);

        var verbs = routes.SelectMany(VerbsOf).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (!verbs.Contains(verb, StringComparer.OrdinalIgnoreCase))
        {
            http.Response.Headers.Allow = string.Join(", ", verbs);
            return Refusals.WriteAsync(http, 405, "verb not taken",
                [new Finding(RequestRules.NoSuchAddress, $"the address '{path}' takes {string.Join(", ", verbs)} and not {verb}")],
                http.RequestAborted);
        }

        var taken = routes.Where(route => VerbsOf(route).Contains(verb, StringComparer.OrdinalIgnoreCase))
            .SelectMany(route => route.Metadata.GetMetadata<IAcceptsMetadata>()?.ContentTypes ?? []).Distinct();
        return Refusals.WriteAsync(http, 415, "unreadable content type",
            [new Finding(RequestRules.Unreadable,
                $"the request's `Content-Type` is '{http.Request.ContentType}', not {string.Join(" or ", taken)}", Field: "Content-Type")],
            http.RequestAborted);
    }

    private static IReadOnlyList<string> VerbsOf(Endpoint route) =>
        route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];

    private static IEnumerable<RouteEndpoint> RoutesAt(HttpContext http) =>
        http.RequestServices.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(route => VerbsOf(route).Count > 0
                && $"/{route.RoutePattern.RawText?.TrimStart('/')}".StartsWith(Root, StringComparison.OrdinalIgnoreCase)
                && new TemplateMatcher(new RouteTemplate(route.RoutePattern), []).TryMatch(http.Request.Path, []));
}
