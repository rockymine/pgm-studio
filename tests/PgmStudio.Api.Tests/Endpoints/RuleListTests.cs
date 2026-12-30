using PgmStudio.Contracts;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using PgmStudio.Criteria;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>The one list of rules: a row for each rule and each criterion, with every column filled where it holds.</summary>
[NotInParallel("api-db")]
public sealed class RuleListTests
{
    private static readonly IReadOnlyList<RuleDto> Rows = [.. RuleList.Rows];

    private static async Task<List<RuleDto>> AskAsync(string query = "")
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        return (await client.GetFromJsonAsync<List<RuleDto>>($"/api/rules{query}", new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
    }

    [Test]
    [Arguments("goal spawn ratio", LayoutRules.ObjectiveSpawnRatio, 3.0, 4.0, "3 to 4 times")]
    [Arguments("goal near own spawn", LayoutRules.ObjectiveSpawnDistance, 40.0, 90.0, "40 to 90 blocks")]
    [Arguments("lane width", LayoutRules.LaneWidth, 10.0, 30.0, "10 to 30 blocks")]
    public async Task A_criterion_is_served_with_the_id_it_cites_and_its_limit_in_words(string name, string rule, double low, double high, string words)
    {
        var row = (await AskAsync($"?rule={Uri.EscapeDataString(name)}")).Single();

        await Assert.That(row.Rule).IsEqualTo(rule);
        var limit = row.Criterion!.Limits[0];
        await Assert.That((limit.Low, limit.High, limit.Words)).IsEqualTo((low, high, words));
    }

    [Test]
    public async Task Every_kept_distance_is_listed_with_its_limit_and_nothing_else()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var listed = await AskAsync("?measure=distance");
        var text = await client.GetStringAsync("/api/rules?measure=distance&format=text");

        await Assert.That(listed.All(rule => rule.Criterion is { Measure: MeasureName.Distance, Limits.Count: > 0 })).IsTrue();
        await Assert.That(listed.Select(rule => rule.Name)).Contains("piece back from road").And.Contains("wall back from wool room");
        await Assert.That(text).Contains("at least 10 blocks to woolRoom (distance, flat line, least), complaint: wall back from wool room");
    }

    [Test]
    public async Task A_distance_states_its_line_by_masks_or_by_its_measure()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var listed = await AskAsync("?measure=distance");
        var text = await client.GetStringAsync("/api/rules?measure=distance&format=text");
        var road = listed.Single(rule => rule.Name == "piece back from road").Statement!;

        await Assert.That(road.Select(line => line.GetProperty("id").GetString()!)).IsEquivalentTo(["piece back from road", "piece back from road"]);
        await Assert.That(road[0].GetProperty("masks")[0].GetProperty("within").GetInt32()).IsEqualTo(2);
        await Assert.That(road[1].TryGetProperty("masks", out _)).IsFalse();
        var wall = listed.Single(rule => rule.Name == "wall back from wool room").Statement!.Single();
        await Assert.That(wall.GetRawText()).IsEqualTo(
            """{"id":"wall back from wool room","for":["wall"],"measure":"distance","way":"flatLine","value":"least","to":["woolRoom"],"least":10,"verdict":"complaint"}""");
        await Assert.That(text).Contains("\"id\":\"piece off goal\",\"for\":[\"tree\"");
    }

    [Test]
    public async Task Every_declared_rule_and_every_criterion_has_its_row()
    {
        await Assert.That(Rows.Where(row => row.Criterion is not null).Select(row => row.Name))
            .IsEquivalentTo(CriteriaCatalogue.All.Select(criterion => criterion.Name));
        await Assert.That(RuleList.ById.Keys.Except(Rows.Select(row => row.Rule).OfType<string>()))
            .IsEquivalentTo(new[] { ObjectiveRules.PairedKnobs }).Because("nothing raises it yet");
        await Assert.That(Rows.Where(row => row.Criterion is null).Select(row => row.Rule).OfType<string>())
            .IsEquivalentTo(RuleList.ById.Values.Where(rule => rule.Name is not null).Select(rule => rule.Rule));
    }

    [Test]
    public async Task A_rule_with_the_verdict_refusal_says_when_and_why_and_no_other_does()
    {
        await Assert.That(Rows.Where(row => row.Verdict == Verdicts.Refusal != row.Stops is not null).Select(row => row.Name)).IsEmpty();
        await Assert.That(Rows.Where(row => row.Verdict == Verdicts.Refusal != row.RefusesAt is { Count: > 0 }).Select(row => row.Name)).IsEmpty();
    }

    [Test]
    public async Task Every_column_holds_a_word_of_its_set()
    {
        await Assert.That(Rows.Select(row => row.Group).Except(CriteriaGroups.All)).IsEmpty();
        await Assert.That(Rows.Select(row => row.Verdict).Except(Verdicts.All)).IsEmpty();
        await Assert.That(Rows.SelectMany(row => row.RefusesAt ?? []).Except(RuleMoments.All)).IsEmpty();
        await Assert.That(Rows.Select(row => row.Question).OfType<string>().Except(RuleQuestions.All)).IsEmpty();
    }

    /// <summary>A criterion's moment follows from what its measure needs, so only a rule a check raises states one.</summary>
    [Test]
    public async Task Only_a_rule_raised_outside_the_criteria_states_a_name_and_a_moment()
    {
        var cited = CriteriaCatalogue.All.Select(criterion => criterion.Alias).OfType<string>().ToHashSet();
        var raised = Statements().ToList();

        await Assert.That(RuleList.ById.Values.Where(rule => rule.Name is not null && cited.Contains(rule.Rule))
            .Where(rule => !raised.Any(statement => Regex.IsMatch(statement, $@"\(\s*{Regex.Escape(string.Join('.', rule.Owner.Split('.')[^2..]))}\s*,")))
            .Select(rule => rule.Rule)).IsEmpty();
        await Assert.That(RuleList.ById.Values.Where(rule => rule.Name is not null && rule.Stops is not RuleStop.None != rule.RefusesAt is { Count: > 0 })
            .Select(rule => rule.Rule)).IsEmpty();
        await Assert.That(RuleList.ById.Values.Where(rule => rule.Name is null && rule.RefusesAt is { Count: > 0 }).Select(rule => rule.Rule)).IsEmpty();
    }

    [Test]
    public async Task Reach_is_asked_by_the_four_rules_that_ask_it_and_each_says_of_what()
    {
        var reach = Rows.Where(row => row.Question == RuleQuestions.Reach).ToList();
        await Assert.That(reach.Select(row => row.Rule).OfType<string>().Distinct())
            .IsEquivalentTo(new[] { RoomFrameRules.RoomUnreachable, ExportRules.NotTraversable, DressingRules.PassAround, DressingRules.SiteNotLevel });
        await Assert.That(reach.All(row => row.Asks is not null)).IsTrue();
    }

    /// <summary>A check that raises an id with a milder severity than a refusal, against the verdict its row states.</summary>
    [Test]
    [Arguments(Verdicts.Decline, @"(?:Severity\.Decline|Declined\()")]
    [Arguments(Verdicts.Report, @"Severity:\s*null")]
    public async Task A_check_that_raises_a_verdict_raises_a_rule_whose_row_is_at_least_that_bad(string verdict, string raised)
    {
        var known = Rows.Where(row => row.Criterion is null).ToDictionary(row => string.Join('.', row.Owner!.Split('.')[^2..]));
        var worse = Verdicts.All[..(Array.IndexOf(Verdicts.All, verdict) + 1)];
        var naming = new Regex(@"\b\w+Rules\.\w+\b");

        var raising = Statements().Where(statement => Regex.IsMatch(statement, raised))
            .SelectMany(statement => naming.Matches(statement)).Select(match => match.Value).Where(known.ContainsKey).Distinct().ToList();

        await Assert.That(raising).IsNotEmpty();
        await Assert.That(raising.Where(name => !worse.Contains(known[name].Verdict))).IsEmpty();
    }

    private static IEnumerable<string> Statements()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(folder!.FullName, "src", "PgmStudio.Criteria"))) folder = folder.Parent;
        var separator = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(Path.Combine(folder.FullName, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{separator}obj{separator}") && !file.Contains($"PgmStudio.Criteria{separator}")).SelectMany(file => File.ReadAllText(file).Split(';'));
    }
}
