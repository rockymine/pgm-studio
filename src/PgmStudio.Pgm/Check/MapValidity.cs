
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

using Dict = Dictionary<string, object?>;

/// <summary>Whether every wool of a map document has a monument, the block a capturing team places it on.</summary>
public static class MapValidity
{
    /// <summary>A complaint for each wool that <c>map.xml</c> leaves out for want of a monument.</summary>
    public static Findings Check(Dict doc)
    {
        var findings = new List<Finding>();
        foreach (var wool in Wools(doc))
        {
            var color = wool.GetValueOrDefault("color") as string
                ?? wool.GetValueOrDefault("id") as string ?? "wool";
            if (!HasMonument(wool))
                findings.Add(new Finding(ObjectiveRules.WoolCapturers,
                    $"the {color} wool has no monument", Severity.Complaint, Field: "wools", Subjects: [color]));
        }
        return new Findings(findings);
    }

    // Capturable iff at least one monument resolves to a block — an inline location or a
    // monument_region reference (the two forms PGM's required <monument> accepts).
    private static bool HasMonument(Dict wool) =>
        (wool.GetValueOrDefault("monuments") as List<object?> ?? [])
        .OfType<Dict>()
        .Any(m => m.GetValueOrDefault("location") is Dict || m.GetValueOrDefault("monument_region") is string { Length: > 0 });

    private static IEnumerable<Dict> Wools(Dict doc) =>
        (doc.GetValueOrDefault("wools") as List<object?> ?? []).OfType<Dict>();
}
