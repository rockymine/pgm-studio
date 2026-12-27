using PgmStudio.Build.Place;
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
    public async Task Two_tree_recipes_stand_as_two_trees()
    {
        var oak = Told(PropStyleLibrary.Turnable(new TreeStyleSaveRequest("oak", TreeForms.Template, "oak", Height: 10)));
        var spruce = Told(PropStyleLibrary.Turnable(new TreeStyleSaveRequest("spruce", TreeForms.Template, "spruce", Height: 10)));
        var tall = Told(PropStyleLibrary.Turnable(new TreeStyleSaveRequest("tall", TreeForms.Template, "oak", Height: 16)));

        await Assert.That(spruce).IsNotEqualTo(oak);
        await Assert.That(tall).IsNotEqualTo(oak);
    }

    [Test]
    public async Task Two_boulder_recipes_stand_as_two_rocks()
    {
        var round = Told(PropStyleLibrary.Turnable(new BoulderStyleSaveRequest("a", BoulderForms.Round, 5, Stone)));
        var outcrop = Told(PropStyleLibrary.Turnable(new BoulderStyleSaveRequest("b", BoulderForms.Outcrop, 5, Stone)));
        var cobble = Told(PropStyleLibrary.Turnable(new BoulderStyleSaveRequest("c", BoulderForms.Round, 5, Cobblestone)));

        await Assert.That(outcrop).IsNotEqualTo(round);
        await Assert.That(cobble).IsNotEqualTo(round);
    }

    private static string Told(TurnablePreviewDto preview)
        => string.Join(',', preview.Columns.Palette) + ":" + string.Join(',', preview.Columns.Cols);

    /// <summary>The sprites a studio with a texture jar draws with: two flat ones is enough for a card to be the
    /// textured kind, since a block with no sprite takes its palette colour.</summary>
    private static PictureSprites Textured() => new(
        BlockTextureSet.Of(new Dictionary<string, BlockSprite>
        {
            ["stone"] = new(2, [120, 120, 120, 255, 120, 120, 120, 255, 120, 120, 120, 255, 120, 120, 120, 255]),
        }), "test-jar");

    [Test]
    public async Task A_house_and_each_of_its_parts_draw_as_a_picture_with_and_without_textures()
    {
        var style = SeedFolder.Houses[0].Style;

        foreach (var part in new string?[] { null, RoomParts.Roof, RoomParts.Wall })
            foreach (var sprites in new[] { Textured(), PictureSprites.Flat })
                await Assert.That(LibraryCards.ContentTypeOf(RoomStylePreview.CardOf(style, sprites, part).Draw()))
                    .IsEqualTo("image/png");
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
