
using PgmStudio.Domain;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Structural validity of a parsed map document against the invariants PGM enforces while loading
/// (proto 1.5.1). The headline rule: every wool needs a monument. PGM reads it with
/// <c>parseRequiredRegionProperty(woolEl, "monument")</c>, which throws
/// <c>InvalidXMLException("Missing required region 'monument'")</c> — so a monument-less wool is an
/// unloadable map, not merely an unplayable one. This document parser is deliberately lenient there (a
/// missing monument resolves to <c>0,0,0</c>), so this check is what stops an invalid <c>map.xml</c> from
/// being exported. A wool's monument is the block where a capturing team places the wool to score.
/// </summary>
public static class MapValidity
{
    /// <summary>
    /// Check a document. A wool with no monument raises <c>OB34</c>: PGM will not load the map. A complaint
    /// until the rule's level says otherwise.
    /// </summary>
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
