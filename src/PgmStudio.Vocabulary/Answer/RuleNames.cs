using System.Collections.Concurrent;
using System.Reflection;

namespace PgmStudio.Vocabulary;

/// <summary>The name and the group each rule's <see cref="RuleAttribute"/> states, by the rule's id.</summary>
public static class RuleNames
{
    private const string Studio = "PgmStudio.";

    private static readonly ConcurrentDictionary<string, (string? Name, string? Group)> Stated = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<Assembly, bool> Read = new();

    /// <summary>The name of <paramref name="rule"/> in words, or the id itself where no loaded assembly states one.</summary>
    public static string NameOf(string? rule) => Of(rule).Name ?? rule ?? "";

    /// <summary>What <paramref name="rule"/> is about, a <see cref="CriteriaGroups"/> word, or null where no loaded assembly states one.</summary>
    public static string? GroupOf(string? rule) => Of(rule).Group;

    private static (string? Name, string? Group) Of(string? rule)
    {
        if (rule is null) return default;
        if (Stated.TryGetValue(rule, out var stated)) return stated;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.GetName().Name?.StartsWith(Studio, StringComparison.Ordinal) != true || Read.ContainsKey(assembly)) continue;
            foreach (var (id, attribute) in RuleCatalog.Attributes(assembly)) Stated[id] = (attribute.Name, attribute.Group);
            Read[assembly] = true;
        }
        return Stated.GetValueOrDefault(rule);
    }
}
