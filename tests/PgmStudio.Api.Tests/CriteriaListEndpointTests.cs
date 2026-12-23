using PgmStudio.Contracts;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary><c>GET /api/rules/criteria</c>: every criterion with the limits it holds a board to.</summary>
[NotInParallel("api-db")]
public sealed class CriteriaListEndpointTests
{
    [Test]
    [Arguments("goal spawn ratio", LayoutRules.ObjectiveSpawnRatio, 3.0, 4.0, "3 to 4 times")]
    [Arguments("goal near own spawn", LayoutRules.ObjectiveSpawnDistance, 40.0, 90.0, "40 to 90 blocks")]
    [Arguments("lane width", LayoutRules.LaneWidth, 10.0, 30.0, "10 to 30 blocks")]
    public async Task A_criterion_is_served_with_the_rule_it_cites_and_its_limit_in_words(string name, string rule, double low, double high, string words)
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var every = await client.GetFromJsonAsync<List<CriterionDto>>("/api/rules/criteria", new JsonSerializerOptions(JsonSerializerDefaults.Web));

        var criterion = every!.Single(criterion => criterion.Name == name);
        await Assert.That(criterion.Rule).IsEqualTo(rule);
        await Assert.That((criterion.Limits[0].Low, criterion.Limits[0].High, criterion.Limits[0].Words)).IsEqualTo((low, high, words));
    }

    [Test]
    public async Task Every_kept_distance_is_listed_with_its_limit_and_nothing_else()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        var listed = await client.GetFromJsonAsync<List<CriterionDto>>("/api/rules/criteria?measure=distance", new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var every = await client.GetFromJsonAsync<List<CriterionDto>>("/api/rules/criteria", new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var text = await client.GetStringAsync("/api/rules/criteria?measure=distance&format=text");

        await Assert.That(listed!.All(criterion => criterion.Measure == MeasureName.Distance && criterion.Limits.Count > 0)).IsTrue();
        await Assert.That(listed!.Select(criterion => criterion.Name)).Contains("tree back from road").And.Contains("wall back from wool room");
        await Assert.That(every!.Count).IsEqualTo(PgmStudio.Criteria.CriteriaCatalogue.All.Count);
        await Assert.That(text).Contains("at least 10 blocks to woolRoom (distance, flat line, least), complaint: wall back from wool room");
    }
}
