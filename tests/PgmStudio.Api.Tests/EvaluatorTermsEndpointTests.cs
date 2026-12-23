using PgmStudio.Contracts;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary><c>GET /api/rules/terms</c>: every evaluator term, with the limit it scores a board against.</summary>
[NotInParallel("api-db")]
public sealed class EvaluatorTermsEndpointTests
{
    private static async Task<List<TermDto>> TermsAsync()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var resp = await client.GetAsync("/api/rules/terms");
        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await resp.Content.ReadFromJsonAsync<List<TermDto>>(new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
    }

    [Test]
    [Arguments("goal-spawn-ratio", LayoutRules.ObjectiveSpawnRatio, 3.0, 4.0, MeasureUnit.Times)]
    [Arguments("goal-spawn-distance", LayoutRules.ObjectiveSpawnDistance, 40.0, 90.0, MeasureUnit.Blocks)]
    [Arguments("laneWidth", LayoutRules.LaneWidth, 10.0, 30.0, MeasureUnit.Blocks)]
    public async Task A_soft_term_is_served_with_the_limit_it_scores_against(string id, string rule, double low, double high, MeasureUnit unit)
    {
        var term = (await TermsAsync()).Single(term => term.Term == id);

        await Assert.That((term.Rule, term.Kind)).IsEqualTo((rule, "soft"));
        await Assert.That((term.Limit!.Low, term.Limit.High, term.Limit.Unit)).IsEqualTo((low, high, unit));
    }

    [Test]
    public async Task A_hard_term_is_served_with_a_limit_only_where_a_criterion_states_it()
    {
        var hard = (await TermsAsync()).Where(term => term.Kind == "hard").ToList();

        await Assert.That(hard).IsNotEmpty();
        await Assert.That(hard.Where(term => term.Limit is not null).Select(term => term.Rule)).IsEquivalentTo([LayoutRules.VoidHop, LayoutRules.CorridorWidth, LayoutRules.SpawnFrontDistance, LayoutRules.WoolFrontFloor]);
    }
}
