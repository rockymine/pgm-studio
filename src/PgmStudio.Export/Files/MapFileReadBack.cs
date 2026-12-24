using PgmStudio.Intent;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>Reads a written <c>map.xml</c> again and compares it with what it was written from.</summary>
public static class MapFileReadBack
{
    /// <summary>What the file changes or lacks, or null.</summary>
    /// <param name="xml">The file as written.</param>
    /// <param name="standing">The intent it was written from, or null where none is known.</param>
    public static Refusal? Fault(string xml, Standing? standing)
    {
        try
        {
            var read = Serializer.ToDict(MapParser.ParseXmlString(xml));
            var (once, twice) = (JsonTree.Canonical(read), JsonTree.Canonical(Serializer.ToDict(Deserializer.FromDict(read))));
            var changed = JsonTree.DiffKeys(once, twice).Union(JsonTree.DiffKeys(twice, once)).ToList();
            if (changed.Count > 0) return Fault($"changes when it is read: {string.Join(", ", changed.Take(6))}");
            var missing = standing is null ? [] : MissingRegions(read, standing).ToList();
            return missing.Count == 0 ? null : Fault($"lacks regions the game settings state: {string.Join(", ", missing)}");
        }
        catch (Exception fault) { return Fault($"can't be read: '{fault.Message}'"); }
    }

    private static Refusal Fault(string says) =>
        new(500, "the map file does not read back", [new Finding(RequestRules.Unhandled, $"the map file the studio wrote {says}")]);

    private static IEnumerable<string> MissingRegions(Dictionary<string, object?> read, Standing standing)
    {
        var facets = RegionCategorizer.DeriveFacets(read).Values;
        var intent = standing.Intent;
        if (intent.Spawns.Any(spawn => standing.ProtectionOf(spawn).Count > 0) && !facets.Any(facet => facet is { Category: "spawn", Subtype: "protection" }))
            yield return "spawn protection";
        if ((intent.Wools ?? []).Any(wool => standing.ProtectionOf(wool).Count > 0) && !facets.Any(facet => facet is { Category: "wool", Subtype: "room" }))
            yield return "wool rooms";
        if (standing.Build is { Areas.Count: > 0 } build && build.ModeFor(intent) == BuildModes.Void && !facets.Any(facet => facet.Category == "build"))
            yield return "build areas";
    }
}
