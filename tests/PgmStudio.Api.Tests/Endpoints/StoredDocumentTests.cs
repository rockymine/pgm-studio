using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Tests;

/// <summary>
/// A document the studio stored with <c>null</c> in a list, which no write gets past the door any more, is answered as
/// unreadable rather than handed to a reader.
///
/// <para>Runs against the <c>pgm_studio_test</c> schema, so it runs serially with the other DB suites.</para>
/// </summary>
[NotInParallel("api-db")]
public sealed class StoredDocumentTests
{
    private static PgmDb OpenDb() => new(PgmDataOptions.ForConnectionString(ApiTestFactory.ConnectionString));

    private static async Task IsUnreadableAsync(HttpClient client, string route)
    {
        var response = await client.GetAsync(route);
        var text = await response.Content.ReadAsStringAsync();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.UnprocessableEntity).Because($"{route}: {text}");
        await Assert.That(text).Contains(RequestRules.StoredUnreadable);
    }

    [Test]
    [Arguments(ArtifactKind.SketchLayoutJson, """{"layers":[null]}""", "sketch")]
    [Arguments(ArtifactKind.MapIntentJson, """{"spawns":[null]}""", "intent")]
    public async Task A_stored_map_document_with_an_empty_entry_is_unreadable(string kind, string stored, string route)
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        var create = await client.PostAsJsonAsync("/api/sketch", new { name = "Weirgate" });
        var slug = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("slug").GetString()!;
        await using (var db = OpenDb())
        {
            var map = await db.Maps.FirstAsync(row => row.Slug == slug);
            await new MapArtifactStore(db).SaveAsync(map.Id, kind, Encoding.UTF8.GetBytes(stored));
        }

        await IsUnreadableAsync(client, $"/api/map/{slug}/{route}");
        await ApiTestFactory.ResetSchemaAsync();
    }

    [Test]
    public async Task A_stored_library_row_with_an_empty_entry_is_unreadable()
    {
        await ApiTestFactory.ResetSchemaAsync();
        using var client = ApiTestFactory.Shared.CreateClient();
        long house, paint, style, theme, loadout, kit;
        await using (var db = OpenDb())
        {
            house = await db.InsertWithInt64IdentityAsync(new HouseStyleRow { Name = "h", Form = """{"storeys":[null]}""" });
            paint = await db.InsertWithInt64IdentityAsync(new HousePaintRow { Name = "p", Rules = "[null]" });
            style = await db.InsertWithInt64IdentityAsync(new StyleRow { Name = "s", Kind = "voronoi", Params = """{"entries":[null]}""" });
            theme = await db.InsertWithInt64IdentityAsync(new ThemeRow { Name = "t", Rules = "[null]" });
            loadout = await db.InsertWithInt64IdentityAsync(new ChestLoadoutRow { Name = "l", Items = "[null]" });
            kit = await db.InsertWithInt64IdentityAsync(new LibraryKitRow { Name = "k", Kit = """{"items":[null]}""" });
        }

        await IsUnreadableAsync(client, $"/api/house-styles/{house}");
        await IsUnreadableAsync(client, $"/api/house-paints/{paint}");
        await IsUnreadableAsync(client, $"/api/styles/{style}");
        await IsUnreadableAsync(client, $"/api/themes/{theme}");
        await IsUnreadableAsync(client, $"/api/loadouts/{loadout}");
        await IsUnreadableAsync(client, $"/api/kits/{kit}");
        await ApiTestFactory.ResetSchemaAsync();
    }
}
