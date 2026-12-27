using System.Net.Http.Json;
using System.Text.Json;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>
/// The tree and boulder cards over HTTP: with a texture jar a recipe is drawn as a picture, and without one it
/// is the flat card — the same two paths a pattern's card takes.
/// </summary>
[NotInParallel("api-db")]
public sealed class StructureCardEndpointsTests
{
    private const string Stone = """{"kind":"solid","id":1,"data":0}""";

    [Test]
    public async Task A_draft_tree_and_boulder_answer_the_blocks_to_turn()
    {
        using var client = ApiTestFactory.Shared.CreateClient();

        foreach (var (route, draft) in new (string, object)[]
                 {
                     ("/api/tree-styles/preview", new TreeStyleSaveRequest("oak", TreeForms.Template, "oak", Height: 10)),
                     ("/api/boulder-styles/preview", new BoulderStyleSaveRequest("rock", BoulderForms.Round, 5, Stone)),
                 })
        {
            var answered = await (await client.PostAsJsonAsync(route, draft)).Content.ReadFromJsonAsync<TurnablePreviewDto>();
            await Assert.That(answered!.Columns.Cols).IsNotEmpty().Because(route);
        }
    }

    [Test]
    public async Task With_a_jar_named_the_house_part_libraries_list_pictures()
    {
        using var client = TexturedFactory.Shared.CreateClient();

        foreach (var route in new[] { "/api/room-styles", "/api/roof-styles", "/api/storey-styles", "/api/porch-styles" })
        {
            var rows = await client.GetFromJsonAsync<JsonElement>(route);
            foreach (var row in rows.EnumerateArray().Take(2))
            {
                var card = row.GetProperty("preview").GetString()!;
                await Assert.That(card).StartsWith("<img class=\"block-render\"");
                var picture = await client.GetAsync(CardPictures.RouteOf(card));
                await Assert.That(picture.Content.Headers.ContentType?.MediaType).IsEqualTo("image/png");
            }
        }
    }
}
