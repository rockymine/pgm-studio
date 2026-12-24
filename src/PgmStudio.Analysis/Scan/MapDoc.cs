namespace PgmStudio.Analysis;

using Dict = Dictionary<string, object?>;

/// <summary>Reads the values of a loosely typed map document: a number, a flag, a list, a name.</summary>
public static class MapDoc
{
    public static Dict AsDict(object? value) => value as Dict ?? [];

    public static List<object?> AsList(object? value) => value as List<object?> ?? [];

    /// <summary>A JSON number whatever the deserializer made of it.</summary>
    public static double? Num(object? value) => value switch
    {
        double d => d,
        long l => l,
        int i => i,
        float f => f,
        _ => null,
    };

    /// <summary>Whether a flag is set, stated as a boolean or as the text <c>true</c> or <c>1</c>.</summary>
    public static bool Truthy(object? value) => value is true
        || (value is string text && (text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1"));

    /// <summary>Each region a spawn states, as the document carries it: a region id or a whole inline region.</summary>
    public static IEnumerable<object?> SpawnRegions(Dict spawn) =>
        AsList(spawn.GetValueOrDefault("regions")).OfType<Dict>().Select(place => place.GetValueOrDefault("region"));

    /// <summary>A material or id as the document spells it, reduced to the one spelling a lookup uses.</summary>
    public static string Normalize(string value) => value.Trim().ToLowerInvariant().Replace('_', ' ');
}
