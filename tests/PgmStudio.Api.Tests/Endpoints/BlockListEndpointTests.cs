using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using PgmStudio.Contracts;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Api.Tests;

/// <summary><c>GET /api/blocks</c> — the block catalogue, and the names it lists read back in a posted material.</summary>
[NotInParallel("api-db")]
public sealed class BlockListEndpointTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Test]
    public async Task Every_block_is_served_with_both_its_names_and_what_its_data_means()
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var served = (await client.GetFromJsonAsync<List<BlockDto>>("/api/blocks", Web))!;

        await Assert.That(served.Select(block => (block.Id, block.Data, block.Name)))
            .IsEquivalentTo(Blocks.All.Select(block => (block.Id, block.Data, block.Name)));
        var vine = served.Single(block => block.Id == Blocks.Vine);
        await Assert.That(vine.Material).IsEqualTo("VINE");
        await Assert.That(vine.Meaning).IsEqualTo("vine");
        await Assert.That(vine.Tags).Contains("climbable");
    }

    [Test]
    [Arguments("\"name\": \"Andesite\"", HttpStatusCode.OK)]
    [Arguments("\"id\": 1, \"data\": 5, \"name\": \"Andesite\"", HttpStatusCode.OK)]
    [Arguments("\"id\": 1, \"data\": 3, \"name\": \"Andesite\"", HttpStatusCode.BadRequest)]
    public async Task A_posted_material_may_state_the_name_and_is_refused_where_its_numbers_are_another_block(
        string fields, HttpStatusCode answered)
    {
        using var client = ApiTestFactory.Shared.CreateClient();
        var body = new StringContent($$"""{ "kind": "solid", {{fields}} }""", Encoding.UTF8, "application/json");
        var answer = await client.PostAsync("/api/terrain/material-preview", body);
        await Assert.That(answer.StatusCode).IsEqualTo(answered);
    }
}
