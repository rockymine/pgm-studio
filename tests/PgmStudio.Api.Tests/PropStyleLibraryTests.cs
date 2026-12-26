using System.Net.Http.Json;
using PgmStudio.Api.Services;
using PgmStudio.Contracts;
using PgmStudio.Build;
using PgmStudio.Vocabulary;
using PgmStudio.Render.Eye;

namespace PgmStudio.Api.Tests;

/// <summary>
/// A tree or boulder recipe's card is kept by what draws it (<see cref="Drawings"/>), and what draws it is the
/// recipe as much as the sample prop standing it up — so two recipes that differ never share a card.
/// </summary>
public sealed class PropStyleLibraryTests
{
    private const string Stone = """{"kind":"solid","id":1,"data":0}""";
    private const string Cobblestone = """{"kind":"solid","id":4,"data":0}""";

    [Test]
    [NotInParallel("api-db")]
    public async Task A_boulder_recipe_keeps_the_rough_edge_it_is_saved_with()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        async Task<BoulderStyleDetail> Read(long id) => (await client.GetFromJsonAsync<BoulderStyleDetail>($"/api/boulder-styles/{id}"))!;
        var stone = new BoulderStyleSaveRequest("a", BoulderForms.Round, 5, Stone, Rough: new StatedRough { Share = 0.1 });

        var saved = (await (await client.PostAsJsonAsync("/api/boulder-styles", stone)).Content.ReadFromJsonAsync<BoulderStyleDetail>())!;
        await Assert.That((await Read(saved.Id)).Rough!.Share).IsEqualTo(0.1);
        await client.PutAsJsonAsync($"/api/boulder-styles/{saved.Id}", stone with { Rough = null });
        await Assert.That((await Read(saved.Id)).Rough).IsNull();

        foreach (var route in new[] { "/api/boulder-styles", "/api/boulder-styles/preview" })
        {
            var refused = await client.PostAsJsonAsync(route, stone with { Name = "b", Rough = new StatedRough { Share = 0.6 } });
            await Assert.That(refused.StatusCode).IsEqualTo(System.Net.HttpStatusCode.BadRequest).Because(route);
            await Assert.That((await refused.Content.ReadFromJsonAsync<RefusalDto>())!.Findings.Single().Field).IsEqualTo("rough.share");
        }
    }

    [Test]
    public async Task Two_tree_recipes_draw_two_cards()
    {
        var oak = PropStyleLibrary.CardOf(new TreeStyleSaveRequest("oak", TreeForms.Template, "oak", Height: 10), PictureSprites.Flat);
        var spruce = PropStyleLibrary.CardOf(new TreeStyleSaveRequest("spruce", TreeForms.Template, "spruce", Height: 10), PictureSprites.Flat);
        var tall = PropStyleLibrary.CardOf(new TreeStyleSaveRequest("tall", TreeForms.Template, "oak", Height: 16), PictureSprites.Flat);

        await Assert.That(spruce).IsNotEqualTo(oak);
        await Assert.That(tall).IsNotEqualTo(oak);
    }

    [Test]
    public async Task Two_boulder_recipes_draw_two_cards()
    {
        var round = PropStyleLibrary.CardOf(new BoulderStyleSaveRequest("a", BoulderForms.Round, 5, Stone), PictureSprites.Flat);
        var angular = PropStyleLibrary.CardOf(new BoulderStyleSaveRequest("b", BoulderForms.Angular, 5, Stone), PictureSprites.Flat);
        var cobble = PropStyleLibrary.CardOf(new BoulderStyleSaveRequest("c", BoulderForms.Round, 5, Cobblestone), PictureSprites.Flat);

        await Assert.That(angular).IsNotEqualTo(round);
        await Assert.That(cobble).IsNotEqualTo(round);
    }

    /// <summary>The sprites a studio with a texture jar draws with: two flat ones is enough for a card to be the
    /// textured kind, since a block with no sprite takes its palette colour.</summary>
    private static PictureSprites Textured() => new(
        BlockTextureSet.Of(new Dictionary<string, BlockSprite>
        {
            ["stone"] = new(2, [120, 120, 120, 255, 120, 120, 120, 255, 120, 120, 120, 255, 120, 120, 120, 255]),
        }), "test-jar");

    [Test]
    public async Task A_studio_with_textures_draws_a_tree_and_a_boulder_as_a_picture_and_without_them_as_a_flat_card()
    {
        var tree = new TreeStyleSaveRequest("oak", TreeForms.Template, "oak", Height: 10);
        var boulder = new BoulderStyleSaveRequest("a", BoulderForms.Round, 5, Stone);

        foreach (var card in new[]
                 {
                     PropStyleLibrary.CardOf(tree, Textured()), PropStyleLibrary.CardOf(boulder, Textured()),
                 })
        {
            await Assert.That(card).StartsWith("<img class=\"block-render\"");
            await Assert.That(card).Contains("data:image/png;base64,");
        }
        await Assert.That(PropStyleLibrary.CardOf(tree, PictureSprites.Flat)).StartsWith("<svg");
        await Assert.That(PropStyleLibrary.CardOf(boulder, PictureSprites.Flat)).StartsWith("<svg");
    }

    [Test]
    public async Task A_house_and_each_of_its_parts_draw_as_a_picture_where_there_are_textures()
    {
        var style = SeedFolder.Houses[0].Style;

        foreach (var part in new string?[] { null, RoomParts.Roof, RoomParts.Wall })
        {
            await Assert.That(LibraryCards.ContentTypeOf(RoomStylePreview.CardOf(style, Textured(), part).Draw()))
                .IsEqualTo("image/png");
            await Assert.That(System.Text.Encoding.UTF8.GetString(RoomStylePreview.CardOf(style, PictureSprites.Flat, part).Draw()!))
                .StartsWith("<svg");
        }
    }

    [Test]
    public async Task Two_tree_recipes_draw_two_textured_cards()
    {
        var oak = PropStyleLibrary.CardOf(new TreeStyleSaveRequest("oak", TreeForms.Template, "oak", Height: 10), Textured());
        var spruce = PropStyleLibrary.CardOf(new TreeStyleSaveRequest("spruce", TreeForms.Template, "spruce", Height: 10), Textured());

        await Assert.That(spruce).IsNotEqualTo(oak);
    }

    /// <summary><b>A copied tree states no species.</b> It is made of the blocks it was cut with, so the row, the
    /// recipe and what the recipe serializes to carry none; a template states the one it grows as, and saving one
    /// without is refused at <c>species</c>.</summary>
    [Test]
    public async Task A_copied_tree_states_no_species_and_a_template_must()
    {
        var cut = new TreeCut("tree-showcase", 8, 1, -493, DateTime.UtcNow);
        var copied = new TreeStyleSaveRequest("acacia-1", TreeForms.Copied, "oak", 9, [[0, 0, 0, 17, 0]], cut);
        var row = PropStyleLibrary.RowOf(copied);
        await Assert.That(row.Species).IsNull();
        await Assert.That(((Build.Reading.RecipeStyle)PropStyleLibrary.TreeOf(row)).Label).IsEqualTo(PieceKinds.Tree);
        await Assert.That(Build.Reading.DressingJson.SerializeStyle(PropStyleLibrary.TreeOf(row))).DoesNotContain("species");

        var template = PropStyleLibrary.RowOf(new TreeStyleSaveRequest("birch", TreeForms.Template, "birch", 12));
        await Assert.That(((Build.Reading.TreeStyle)PropStyleLibrary.TreeOf(template)).Species).IsEqualTo("birch");
        var refused = PropStyleLibrary.Check(new TreeStyleSaveRequest("bare", TreeForms.Template, null, 12));
        await Assert.That(refused.Refusals.Single().Field).IsEqualTo("species");
    }
}
