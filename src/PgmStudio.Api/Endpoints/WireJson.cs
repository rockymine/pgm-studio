using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.Api.Endpoints;

/// <summary>
/// The JSON the wire is written in, stated once for the two parties that have to agree on it: the endpoints
/// that write an answer and the generator that publishes what an answer is. A setting stated on one and not
/// the other is a schema describing a different wire.
/// </summary>
internal static class WireJson
{
    private static readonly Lock Writing = new();

    /// <summary>The options the wire is written with, for code that publishes a value outside a route.</summary>
    public static JsonSerializerOptions Options { get; } = Configured();

    /// <summary>A closed set crosses as camelCased words such as <c>"solid"</c>, and options already
    /// stating that are left unwritten.</summary>
    public static void Configure(JsonSerializerOptions json)
    {
        lock (Writing)
        {
            if (!json.Converters.OfType<JsonStringEnumConverter>().Any())
                json.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        }
    }

    private static JsonSerializerOptions Configured()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Configure(options);
        return options;
    }
}
