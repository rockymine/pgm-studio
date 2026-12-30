using FastEndpoints;
using PgmStudio.Api.Access;
using PgmStudio.Contracts;
using PgmStudio.Data.Access;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>Every rule of the studio, one row for each name; each filter narrows, and one that matches nothing answers an empty list.</summary>
[Operation(Area.Rules, "List every rule with its verdict and its limits")]
public sealed class RulesEndpoint : EndpointWithoutRequest<List<RuleDto>>
{
    private static readonly string[] Measures = [.. Enum.GetValues<MeasureName>().Select(name => name.Spoken())];

    public override void Configure()
    {
        Get("/rules");
        Description(b => b.AlsoText().Reads(
            new QueryWord("rule", "The rules of one name, `everything reached`, or of one id, `WL12`; criteria split from one rule share its id."),
            new QueryWord("for", "Only the criteria that judge this kind of piece, or this word of a rule, such as `goal`.", [.. RuleList.KindWords]),
            new QueryWord("group", "Only the rules about this.", CriteriaGroups.All),
            new QueryWord("family", "Only the rules whose id has these letters: `WL`, `SR`."),
            new QueryWord("category", "Only the rules a caller answers the same way.",
                [.. Enum.GetNames<RuleCategory>().Select(Camel)]),
            new QueryWord("concerns", "Only the rules about this. Repeated, it narrows: the rules about every one "
                + "named.", [.. Enum.GetNames<RuleConcern>().Select(Camel)]),
            new QueryWord("measure", "Only the criteria that hold this measure to a limit: `distance` lists every distance kept.", Measures)));
    }

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];

    public override async Task HandleAsync(CancellationToken ct)
    {
        var family = Query<string>("family", isRequired: false);
        var rule = Query<string>("rule", isRequired: false);

        if (!Word<RuleCategory>("category", out var category)) { await Mistyped("category", Enum.GetNames<RuleCategory>(), ct); return; }
        if (!OneOf("group", CriteriaGroups.All, out var group)) { await Mistyped("group", CriteriaGroups.All, ct); return; }
        if (!OneOf("measure", Measures, out var measure)) { await Mistyped("measure", Measures, ct); return; }
        if (!OneOf("for", RuleList.KindWords, out var kind)) { await Mistyped("for", RuleList.KindWords, ct); return; }

        var concerns = new List<RuleConcern>();
        foreach (var asked in HttpContext.Request.Query["concerns"])
        {
            if (!Enum.TryParse<RuleConcern>(asked, ignoreCase: true, out var concern))
            {
                await Mistyped("concerns", Enum.GetNames<RuleConcern>(), ct);
                return;
            }
            concerns.Add(concern);
        }

        List<RuleDto> rows =
        [
            .. RuleList.Rows
                .Where(row => family is null || Same(row.Family, family))
                .Where(row => rule is null || Same(row.Rule, rule) || Same(row.Name, rule))
                .Where(row => group is null || row.Group == group)
                .Where(row => kind is null || RuleList.Judges(row, kind))
                .Where(row => category is null || row.Category == category)
                .Where(row => concerns.All(concern => row.Concerns?.Contains(concern) ?? false))
                .Where(row => measure is null || (row.Criterion is { Limits.Count: > 0 } criterion && criterion.Measure?.Spoken() == measure)),
        ];
        if (TextAnswer.Wanted(HttpContext)) await TextAnswer.WriteAsync(HttpContext, Text(rows), ct);
        else await Send.OkAsync(rows, ct);
    }

    private static bool Same(string? stated, string asked) => string.Equals(stated, asked, StringComparison.OrdinalIgnoreCase);

    private static string Text(IReadOnlyList<RuleDto> rules) =>
        string.Concat(rules.GroupBy(rule => rule.Criterion?.Kind ?? rule.Group, StringComparer.Ordinal)
            .OrderBy(about => about.Key, StringComparer.Ordinal)
            .Select(about => $"{about.Key}\n{string.Concat(about.Select(Line))}"));

    private static string Line(RuleDto rule)
    {
        if (rule.Criterion is not { } criterion) return $"  {rule.Verdict}: {rule.Name}\n";
        var stated = string.Concat((rule.Statement ?? []).Select(line => $"    {line.GetRawText()}\n"));
        var limits = string.Join(", ", criterion.Limits.Select(limit => limit.Words));
        var to = criterion.Against is { } other ? $" to {(criterion.Whose is { } whose ? $"{whose.Spoken()} " : "")}{other}" : "";
        string[] read = criterion is { Measure: { } measure, Way: { } way, Value: { } value }
            ? [measure.Spoken(), way.Spoken(), value.Spoken(), .. criterion.Found is { } found ? [found] : Array.Empty<string>(),
                .. criterion.Over is { } over ? [$"over {over}"] : Array.Empty<string>()]
            : [];
        return $"  {(limits.Length > 0 ? limits : "holds")}{to}{(read.Length > 0 ? $" ({string.Join(", ", read)})" : "")}, {rule.Verdict}: {rule.Name}\n{stated}";
    }

    /// <summary>Read a closed-set query parameter. False when one was asked for and is not a word of the set;
    /// true with <paramref name="word"/> null when it was not asked for at all.</summary>
    private bool Word<TWord>(string parameter, out TWord? word) where TWord : struct, Enum
    {
        word = null;
        if (Query<string>(parameter, isRequired: false) is not { } asked) return true;
        if (!Enum.TryParse<TWord>(asked, ignoreCase: true, out var parsed)) return false;
        word = parsed;
        return true;
    }

    private bool OneOf(string parameter, IReadOnlyList<string> words, out string? word)
    {
        var asked = Query<string>(parameter, isRequired: false);
        word = words.FirstOrDefault(each => asked is not null && Same(each, asked));
        return asked is null || word is not null;
    }

    private Task Mistyped(string parameter, IEnumerable<string> words, CancellationToken ct) =>
        Refusals.WriteAsync(HttpContext, 400, $"unknown {parameter}",
            [new Finding(
                RequestRules.Unreadable,
                $"the request's `{parameter}` is not one of {string.Join(", ", words.Select(word => word.ToLowerInvariant()))}",
                Field: parameter)],
            ct);
}

/// <summary>Store what a finding of <c>{rule}</c> does on this studio, over the configuration and the mode, and answer every row of the id.</summary>
[Operation(Area.Rules, "Set what a finding citing a rule does on this studio")]
public sealed class RuleLevelPutEndpoint(RuleLevelStore levels, Callers callers) : Endpoint<RuleLevelRequest, List<RuleDto>>
{
    public override void Configure()
    {
        Put("/rules/{rule}/level");
        Policies(AccessPolicies.Admin);
        Description(b => b.Refuses(400, 404));
    }

    public override async Task HandleAsync(RuleLevelRequest request, CancellationToken ct)
    {
        var rule = Route<string>("rule") ?? "";
        if (!RuleList.ById.ContainsKey(rule))
        {
            await RuleLevelRefusals.NoRuleAsync(HttpContext, rule, ct);
            return;
        }
        if (!RuleLevels.IsValid(request.Level))
        {
            await Refusals.UnreadableAsync(HttpContext, "no such level",
                $"the request's `level` '{request.Level}' is not one of {string.Join(", ", RuleLevels.All)}",
                ct, field: "level");
            return;
        }
        var caller = await callers.OfAsync(HttpContext, ct);
        await levels.PutAsync(rule, request.Level, caller.Name ?? "local", ct);
        RulePolicy.Store(await levels.AllAsync(ct));
        await Send.OkAsync([.. RuleList.Rows.Where(row => row.Rule == rule)], ct);
    }
}

/// <summary>Take an admin's level off <c>{rule}</c>, whether or not it had one, and answer every row of the id.</summary>
[Operation(Area.Rules, "Take an admin's level off a rule")]
public sealed class RuleLevelRemoveEndpoint(RuleLevelStore levels) : EndpointWithoutRequest<List<RuleDto>>
{
    public override void Configure()
    {
        Delete("/rules/{rule}/level");
        Policies(AccessPolicies.Admin);
        Description(b => b.Refuses(404));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var rule = Route<string>("rule") ?? "";
        if (!RuleList.ById.ContainsKey(rule))
        {
            await RuleLevelRefusals.NoRuleAsync(HttpContext, rule, ct);
            return;
        }
        await levels.RemoveAsync(rule, ct);
        RulePolicy.Store(await levels.AllAsync(ct));
        await Send.OkAsync([.. RuleList.Rows.Where(row => row.Rule == rule)], ct);
    }
}

internal static class RuleLevelRefusals
{
    public static Task NoRuleAsync(HttpContext http, string rule, CancellationToken ct) =>
        Refusals.WriteAsync(http, 404, "no rule",
            [new Finding(RequestRules.NoSuchSubject, $"rule '{rule}' is not a rule the studio declares", Field: "rule")],
            ct);
}
