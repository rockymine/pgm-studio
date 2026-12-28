using PgmStudio.Data.Schema;
using PgmStudio.Data.Theme;
using PgmStudio.Vocabulary;

namespace PgmStudio.Data.Tests;

/// <summary>The store of the library's patterns and themes.</summary>
[NotInParallel]
public sealed class ThemeStoreTests
{
    [Test]
    public async Task Styles_are_browsable_by_kind()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var store = new ThemeStore(db);

        var id = await store.CreateStyleAsync(new StyleRow { Name = "cobble patches", Kind = MaterialKind.Voronoi, Params = "{\"kind\":\"voronoi\"}" });
        await store.CreateStyleAsync(new StyleRow { Name = "stone", Kind = MaterialKind.Solid, Params = "{\"kind\":\"solid\"}" });

        var voronoi = await store.ListStylesAsync(MaterialKind.Voronoi);
        await Assert.That(voronoi.Count).IsEqualTo(1);
        await Assert.That(voronoi[0].Name).IsEqualTo("cobble patches");
        await Assert.That((await store.ListStylesAsync()).Count).IsEqualTo(2);
        await Assert.That((await store.GetStyleAsync(id))!.Kind).IsEqualTo(MaterialKind.Voronoi);
    }

    [Test]
    public async Task A_theme_is_one_row_of_rules_that_is_replaced_and_forgotten()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var store = new ThemeStore(db);

        var id = await store.CreateThemeAsync(new ThemeRow { Name = "meadow", Rules = """[{"id":"fill"}]""" });
        await Assert.That((await store.GetThemeAsync(id))!.Rules).IsEqualTo("""[{"id":"fill"}]""");

        await Assert.That(await store.UpdateThemeAsync(id, new ThemeRow { Name = "meadow at dusk", Rules = "[]" })).IsTrue();
        var row = await store.GetThemeAsync(id);
        await Assert.That((row!.Name, row.Rules)).IsEqualTo(("meadow at dusk", "[]"));
        await Assert.That(await store.UpdateThemeAsync(id + 999, new ThemeRow { Name = "nowhere", Rules = "[]" })).IsFalse();

        await store.DeleteThemeAsync(id);
        await Assert.That(await store.ListThemesAsync()).IsEmpty();
    }
}
