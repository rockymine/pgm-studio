using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PgmStudio.Client.Components;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Pages;

public partial class Rules
{
    [Inject] private RuleBook Book { get; set; } = default!;
    [Inject] private NavigationManager Nav { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private StudioAccess Access { get; set; } = default!;

    /// <summary>The name or the id of the rule the address opens on: <c>/rules?rule=EX1</c>.</summary>
    [SupplyParameterFromQuery(Name = "rule")] public string? Asked { get; set; }

    private enum Kind { All, Checks, Layout }

    /// <summary>The facet a count leaves out, so a filter's own options count what picking them would show.</summary>
    private enum Facet { None, Kind, Category, Concerns }

    private static readonly (Kind Value, string Label)[] Kinds =
    [
        (Kind.All, "All"),
        (Kind.Checks, "Checks"),
        (Kind.Layout, "Layout"),
    ];

    private IReadOnlyList<RuleDto>? rules;
    private ElementReference list;

    private string query = "";
    private Kind kind = Kind.All;
    private RuleCategory? category;
    private readonly HashSet<RuleConcern> concerns = [];
    private string? selected;
    private bool reveal;
    private bool admin;
    private bool settingLevel;
    private string? levelError;

    /// <summary>The levels an admin picks between: none of their own (the configuration or the code decides), always
    /// stop, never stop, never stop and read as a number against its range.</summary>
    private static readonly (string? Value, string Label)[] LevelChoices =
    [
        (null, "Studio default"),
        (RuleLevels.Refuse, "Stops the work"),
        (RuleLevels.Hint, "Warns only"),
        (RuleLevels.Measure, "Measures only"),
    ];

    protected override async Task OnParametersSetAsync()
    {
        if (rules is null)
        {
            rules = await Book.RulesAsync();
            try { admin = await Access.IsAdminAsync(); } catch (HttpRequestException) { admin = false; }
        }
        if (RuleBook.Find(rules, Asked) is { } asked && asked.Name != selected)
        {
            selected = asked.Name;
            reveal = true;
        }
        selected ??= Shown.FirstOrDefault()?.FirstOrDefault()?.Name;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await JS.InvokeVoidAsync("studio.icons");
        if (!reveal) return;
        reveal = false;
        await JS.InvokeVoidAsync("studio.revealSelected", list);
    }

    private RuleDto? Selected => rules is null ? null : RuleBook.Find(rules, selected);

    private List<IGrouping<string, RuleDto>> Shown =>
        (rules ?? []).Where(rule => Passes(rule, Facet.None))
            .GroupBy(rule => rule.Group)
            .OrderBy(group => Array.IndexOf(CriteriaGroups.All, group.Key))
            .ToList();

    private IEnumerable<RuleConcern> AllConcerns =>
        (rules ?? []).SelectMany(Concerns).Distinct()
            .OrderBy(RuleWords.ConcernLabel, StringComparer.Ordinal);

    private string CountText
    {
        get
        {
            var total = rules?.Count ?? 0;
            var shown = Count(rule => Passes(rule, Facet.None));
            return shown == total ? $"{total} rules" : $"{shown} of {total} rules";
        }
    }

    private static IReadOnlyList<RuleConcern> Concerns(RuleDto rule) => rule.Concerns ?? [];

    private static bool IsKind(RuleDto rule, Kind value) => value switch
    {
        Kind.Checks => !RuleWords.IsLayoutRule(rule),
        Kind.Layout => RuleWords.IsLayoutRule(rule),
        _ => true,
    };

    private bool Passes(RuleDto rule, Facet ignore)
    {
        if (query.Trim() is { Length: > 0 } words
            && !new[] { rule.Name, rule.Rule, rule.Means, rule.Asks }
                .Any(text => text?.Contains(words, StringComparison.OrdinalIgnoreCase) == true)) return false;
        if (ignore != Facet.Kind && !IsKind(rule, kind)) return false;
        if (ignore != Facet.Category && category is not null && rule.Category != category) return false;
        if (ignore != Facet.Concerns && !concerns.All(Concerns(rule).Contains)) return false;
        return true;
    }

    private int Count(Func<RuleDto, bool> keep) => (rules ?? []).Count(keep);

    private IEnumerable<RuleDto> SameQuestion(RuleDto rule) =>
        rule.Question is null ? [] : (rules ?? []).Where(other => other.Question == rule.Question);

    private void PickKind(Kind value)
    {
        kind = value;
        if (value == Kind.Layout) category = null;
        reveal = true;
    }

    private void PickCategory(RuleCategory? value)
    {
        category = category == value ? null : value;
        if (category is not null && kind == Kind.Layout) kind = Kind.All;
        reveal = true;
    }

    private void ToggleConcern(RuleConcern concern)
    {
        if (!concerns.Remove(concern)) concerns.Add(concern);
        reveal = true;
    }

    private void Reveal() => reveal = true;

    private void Select(string rule)
    {
        selected = rule;
        Nav.NavigateTo(Nav.GetUriWithQueryParameter("rule", rule), replace: true);
    }

    /// <summary>What a finding citing <paramref name="rule"/> does here, and who said so.</summary>
    private static string LevelText(RuleDto rule)
    {
        var by = rule.LevelSource switch
        {
            RuleLevelSources.Mode => "set by the studio's minimal mode",
            RuleLevelSources.Tier => "because the studio measures this rule rather than enforcing it",
            RuleLevelSources.Config => "set in the studio's configuration",
            RuleLevelSources.Studio => "set by an admin",
            _ => "",
        };
        return rule.Level switch
        {
            RuleLevels.Refuse => $"Stops the work wherever a check asks, {by}.",
            RuleLevels.Hint => $"Never stops the work: the finding is shown beside the result, {by}.",
            RuleLevels.Measure => $"Never stops the work: the finding is shown as the number it measured against its range, {by}.",
            _ => RuleWords.VerdictSays(rule),
        };
    }

    /// <summary>The level an admin has set on <paramref name="rule"/>, or null where the rule has none of its own.</summary>
    private static string? StudioLevel(RuleDto rule) => rule.LevelSource == RuleLevelSources.Studio ? rule.Level : null;

    private async Task SetLevelAsync(RuleDto rule, string? level)
    {
        settingLevel = true;
        levelError = null;
        var set = rule.Rule is { } id && await Book.SetLevelAsync(id, level);
        settingLevel = false;
        if (!set)
        {
            levelError = "Couldn't change the level. Try again.";
            return;
        }
        rules = await Book.RulesAsync();
    }
}
