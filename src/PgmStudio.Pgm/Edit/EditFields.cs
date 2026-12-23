using System.Text.RegularExpressions;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Editing;

using Dict = Dictionary<string, object?>;

/// <summary>An entry about to be written into a map document.</summary>
/// <param name="Map">The document as it stands.</param>
/// <param name="Payload">The entry as the request states it.</param>
public sealed record DocumentEntry(Dict Map, Dict Payload);

/// <summary>The checked fields of the entries an edit writes.</summary>
public static partial class EditFields
{
    private const string Rule = "the apply rule";
    private const string Filter = "the filter";

    private static readonly string[] RuleFilters =
        ["enter", "leave", "block", "block_place", "block_break", "block_physics", "block_place_against", "use", "filter"];
    private static readonly string[] Actions = ["kit", "lend_kit", "velocity", "message"];
    private static readonly string[] BuiltinFilters = ["never", "always"];
    private static readonly string[] BuiltinRegions = ["everywhere", "nowhere"];

    /// <summary>What an apply rule has to state one of.</summary>
    public static FieldRow<DocumentEntry> RuleStates { get; } =
        new FieldRow<DocumentEntry, object?>("map", "apply_rules[]", "region, filter or action", EditRules.EmptyApplyRule, Severity.Refusal,
            new AnyValue(), entry => [new("region", RuleFilters.Concat(Actions).Append("region").FirstOrDefault(key => Text(entry, key).Length > 0), Rule)],
            MustState: true);

    /// <summary>The region and the filters an apply rule names; text written in place of an id is not asked.</summary>
    public static IReadOnlyList<FieldRow<DocumentEntry>> RuleNames { get; } =
    [
        Names("apply_rules[].region", "region", entry => [new("region", Simple(entry, "region"), Rule)],
            map => [.. Keys(map, "regions"), .. BuiltinRegions]),
        .. RuleFilters.Select(key => Names($"apply_rules[].{key}", $"{key} filter", entry => [new(key, Simple(entry, key), Rule)],
            map => [.. Filters(map), .. Keys(map, "regions")])),
    ];

    /// <summary>The filters and the region a filter names.</summary>
    public static IReadOnlyList<FieldRow<DocumentEntry>> FilterNames { get; } =
    [
        Names("filters[].children", "filter", entry => (entry.Payload.GetValueOrDefault("children") as List<object?> ?? []).OfType<string>()
            .Select(id => new FieldPlace<string?>("children", id, Filter)), Filters),
        Names("filters[].child", "filter", entry => [new("child", Text(entry, "child"), Filter)], Filters),
        Names("filters[].filter", "filter", entry => [new("filter", Text(entry, "filter"), Filter)], Filters),
        Names("filters[].region", "region", entry => Text(entry, "type") is "blocks" or "region"
            ? [new("region", Text(entry, "region"), Filter)] : [], map => Keys(map, "regions")),
    ];

    /// <summary>How many regions a compound region holds.</summary>
    public static IReadOnlyList<FieldRow<DocumentEntry>> Children { get; } =
        [Holds(1, type => type == "negative"), Holds(2, type => type != "negative")];

    private static FieldRow<DocumentEntry> Holds(int least, Func<string, bool> of) =>
        new FieldRow<DocumentEntry, double?>("map", "regions[].children", "regions", EditRules.Inapplicable, Severity.Refusal,
            new NumberIn("regions", Least: least), entry => of(Text(entry, "type"))
                ? [new("child_ids", (entry.Payload.GetValueOrDefault("child_ids") as List<object?> ?? []).Count, "the compound region")] : []);

    private static FieldRow<DocumentEntry> Names(string field, string noun, Func<DocumentEntry, IEnumerable<FieldPlace<string?>>> places,
        Func<Dict, IEnumerable<string>> ids) =>
        new FieldRow<DocumentEntry, string?>("map", field, noun, EditRules.UnresolvedReference, Severity.Refusal, new StatedId(), places,
            Ids: entry => ids(entry.Map).ToHashSet(StringComparer.Ordinal));

    private static IEnumerable<string> Filters(Dict map) => [.. Keys(map, "filters"), .. DocAccess.TeamIds(map), .. BuiltinFilters];

    private static IEnumerable<string> Keys(Dict map, string key) => (map.GetValueOrDefault(key) as Dict)?.Keys ?? Enumerable.Empty<string>();

    private static string Text(DocumentEntry entry, string key) => entry.Payload.GetValueOrDefault(key) as string ?? "";

    private static string? Simple(DocumentEntry entry, string key) => SimpleRef().IsMatch(Text(entry, key)) ? Text(entry, key) : null;

    [GeneratedRegex("^[A-Za-z0-9_-]+$")] private static partial Regex SimpleRef();
}
