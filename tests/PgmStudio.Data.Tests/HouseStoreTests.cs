using PgmStudio.Data.Schema;
using PgmStudio.Data.Theme;

namespace PgmStudio.Data.Tests;

/// <summary>The library's house forms and house paints, each kept in rows of its own.</summary>
[NotInParallel]
public sealed class HouseStoreTests
{
    [Test]
    public async Task A_form_is_stored_listed_replaced_and_forgotten()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var store = new HouseStore(db);

        var hut = await store.CreateStyleAsync(new HouseStyleRow { Name = "hut", Form = """{"beams":1}""", Footprint = "8x8" });
        var hall = await store.CreateStyleAsync(new HouseStyleRow { Name = "hall", Form = "{}", Footprint = "16x9" });

        await Assert.That((await store.ListStylesAsync()).Select(row => row.Id).ToArray()).IsEquivalentTo(new[] { hall, hut });
        await Assert.That(await store.UpdateStyleAsync(hut, new HouseStyleRow { Name = "shed", Form = """{"beams":2}""", Footprint = "9x9" })).IsTrue();
        var kept = (await store.GetStyleAsync(hut))!;
        await Assert.That((kept.Name, kept.Form, kept.Footprint)).IsEqualTo(("shed", """{"beams":2}""", "9x9"));

        await store.DeleteStyleAsync(hut);
        await Assert.That(await store.GetStyleAsync(hut)).IsNull();
        await Assert.That(await store.UpdateStyleAsync(hut, kept)).IsFalse();
    }

    [Test]
    public async Task A_paint_is_stored_listed_replaced_and_forgotten()
    {
        await TestDb.ResetSchemaAsync();
        await using var db = TestDb.Connect();
        var store = new HouseStore(db);

        var clay = await store.CreatePaintAsync(new HousePaintRow { Name = "clay", Rules = "[]" });
        var brick = await store.CreatePaintAsync(new HousePaintRow { Name = "brick", Rules = "[]" });

        await Assert.That((await store.ListPaintsAsync()).Select(row => row.Id).ToArray()).IsEquivalentTo(new[] { brick, clay });
        await Assert.That(await store.UpdatePaintAsync(clay, new HousePaintRow { Name = "loam", Rules = """[{"id":"wall"}]""" })).IsTrue();
        var kept = (await store.GetPaintAsync(clay))!;
        await Assert.That((kept.Name, kept.Rules)).IsEqualTo(("loam", """[{"id":"wall"}]"""));

        await store.DeletePaintAsync(clay);
        await Assert.That(await store.GetPaintAsync(clay)).IsNull();
        await Assert.That(await store.UpdatePaintAsync(clay, kept)).IsFalse();
    }
}
