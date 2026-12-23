using System.Text.RegularExpressions;

namespace PgmStudio.Pgm.Editing;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Adds an apply-rule to the doc dict's stack. Rules carry no id in the PGM model, so a stable synthetic
/// <c>rule_&lt;n&gt;</c> is backfilled — positional, so it survives save and reload. A rule must carry a
/// region, a filter or an action, and its filter/region refs may be ids or inline descriptors: only a plain
/// id that resolves to nothing is rejected.
/// </summary>
public static partial class ApplyRuleEditor
{
    private const string IdPrefix = "rule_";

    public static Dict CreateApplyRule(Dict data, Dict payload)
    {
        Validate(data, payload);
        var rules = EnsureRuleIds(data);
        var used = rules.OfType<Dict>().Select(r => r.GetValueOrDefault("id") as string).Where(x => x is not null).ToHashSet();
        var n = 1;
        while (used.Contains($"{IdPrefix}{n}")) n++;
        var rule = new Dict(payload.Where(kv => kv.Key != "id")) { ["id"] = $"{IdPrefix}{n}" };
        rules.Add(rule);
        return new Dict { ["id"] = rule["id"] };
    }

    // ── helpers ───────────────────────────────────────────────────────────────────
    private static List<object?> Rules(Dict data)
    {
        if (data.GetValueOrDefault("apply_rules") is not List<object?> list) { list = []; data["apply_rules"] = list; }
        return list;
    }

    private static List<object?> EnsureRuleIds(Dict data)
    {
        var rules = Rules(data);
        var nextN = 1 + rules.OfType<Dict>()
            .Select(r => r.GetValueOrDefault("id") as string)
            .Select(id => id is not null && RuleId().Match(id) is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0)
            .DefaultIfEmpty(0).Max();
        foreach (var rule in rules.OfType<Dict>())
            if (rule.GetValueOrDefault("id") is not string s || s.Length == 0)
                rule["id"] = $"{IdPrefix}{nextN++}";
        return rules;
    }

    private static void Validate(Dict data, Dict payload)
    {
        var entry = new DocumentEntry(data, payload);
        EditException.Hold([EditFields.RuleStates], entry, EditException.NotApplicable);
        EditException.Hold(EditFields.RuleNames, entry, EditException.UnresolvedReference);
    }

    [GeneratedRegex(@"^rule_(\d+)$")] private static partial Regex RuleId();
}
