using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary><c>M0135</c> writes what a stored paint rule asks of the ground as an outline and masks, and leaves every other byte.</summary>
[NotInParallel]
public sealed class PaintRulesStateMasksMigrationTests
{
    private const string Old = """
        {"modifiers":[{"id":"beck","op":"river"},{"id":"cut","op":"canyon"}],"paint" : [ {"id":"scree","slope":[40,null],"y":[70,90],"patchFloor":12},
          {"id":"sand","depth":3,"material":{"kind":"solid","id":13}} ,{"id":"shore","near":{"width":3,"fluid":"mère"}},{"id":"bed","near":{"width":0,"fluid":"beck"}},
          {"id":"edge","near":{"modifier":"cut","width":2},"slope":[null,8]},{"id":"floor","near":{"modifier":"cut","width":0}},
          {"id":"moss","near":{"place":"yard","width":0},"noise":{"cell":4,"above":0.45,"seed":7}},{"id":"wet","near":{"modifier":"beck","width":1},"noise":{"cell":4,"above":0.45,"seed":-3}},{"id":"bare","near":{"modifier":"cut"},"noise":{}},{"id":"all"}],"name":"moor","depth":4}
        """;

    private const string New = """
        {"modifiers":[{"id":"beck","op":"river"},{"id":"cut","op":"canyon"}],"paint" : [ {"id":"scree","patchFloor":12,"masks":[{"kind":"slope","from":41},{"kind":"height","from":70,"to":90}]},
          {"id":"sand","material":{"kind":"solid","id":13},"masks":[{"kind":"depth","to":3}]} ,{"id":"shore","masks":[{"kind":"depth","to":1},{"kind":"blocks","of":"mère","side":"around","within":3}]},{"id":"bed","masks":[{"kind":"blocks","of":"beck","side":"above"}]},
          {"id":"edge","masks":[{"kind":"depth","to":1},{"kind":"slope","to":8},{"kind":"blocks","of":"cut","side":"around","within":2}]},{"id":"floor","outline":{"of":"cut"}},
          {"id":"moss","outline":{"of":"yard"},"masks":[{"kind":"noise","seed":7,"scale":4,"from":0.424}]},{"id":"wet","masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["water"],"of":"beck","side":"around","within":1},{"kind":"noise","seed":4294967293,"scale":4,"from":0.424}]},{"id":"bare","masks":[{"kind":"depth","to":1},{"kind":"blocks","of":"cut","side":"around","within":3},{"kind":"noise","seed":1,"scale":8,"from":0.485}]},{"id":"all"}],"name":"moor","depth":4}
        """;

    private const string Back = """
        {"modifiers":[{"id":"beck","op":"river"},{"id":"cut","op":"canyon"}],"paint" : [ {"id":"scree","patchFloor":12,"slope":[40,null],"y":[70,90]},
          {"id":"sand","material":{"kind":"solid","id":13},"depth":3} ,{"id":"shore","near":{"fluid":"mère","width":3}},{"id":"bed","near":{"fluid":"beck","width":0}},
          {"id":"edge","slope":[null,8],"near":{"modifier":"cut","width":2}},{"id":"floor","near":{"modifier":"cut","width":0}},
          {"id":"moss","noise":{"cell":4,"above":0.45,"seed":7},"near":{"place":"yard","width":0}},{"id":"wet","near":{"modifier":"beck","width":1},"noise":{"cell":4,"above":0.45,"seed":-3}},{"id":"bare","near":{"modifier":"cut","width":3},"noise":{"cell":8,"above":0.5,"seed":1}},{"id":"all"}],"name":"moor","depth":4}
        """;

    [Test]
    [Arguments("refinement_json")]
    [Arguments("sketch_layout_json")]
    public async Task The_conditions_of_a_rule_become_masks_and_the_way_back_states_them_again(string kind)
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 134);
        try
        {
            long artifactId;
            await using (var db = TestDb.Connect())
                artifactId = StoredDocumentRows.Artifact(db, "board", kind, Old);

            for (var run = 0; run < 2; run++)
            {
                SchemaMigrator.MigrateUp(TestDb.ConnectionString, 135);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(New);
                SchemaMigrator.MigrateDown(TestDb.ConnectionString, 134);
                await using (var db = TestDb.Connect())
                    await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(Back);
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
