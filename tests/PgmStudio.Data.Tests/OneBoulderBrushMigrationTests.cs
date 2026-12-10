using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0104</c> restates every boulder form <c>arceon</c> as <c>round</c>, the <c>boulder_style.form</c> column
/// with it, and every carve brush <c>arceon</c> as <c>boulder</c>, with every other byte as it was. Rolls the
/// schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class OneBoulderBrushMigrationTests
{
    private const string Dressing = """
        {"props":[{"kind":"boulder","id":"b1","form" : "arceon","size":4},{"kind":"boulder","id":"b2","form":"cairn"}],
         "modifiers":[{"kind":"tunnel","brush":"arceon"},{"kind":"tunnel","brush":"tube"}],"name":"arceon"}
        """;

    private const string DressingCarried = """
        {"props":[{"kind":"boulder","id":"b1","form" : "round","size":4},{"kind":"boulder","id":"b2","form":"cairn"}],
         "modifiers":[{"kind":"tunnel","brush":"boulder"},{"kind":"tunnel","brush":"tube"}],"name":"arceon"}
        """;

    [Test]
    public async Task Every_stored_arceon_form_and_brush_is_carried_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 103);
        try
        {
            long boardId, artifactId, boulderId;
            await using (var db = TestDb.Connect())
            {
                boardId = StoredDocumentRows.Board(db, Dressing);
                artifactId = StoredDocumentRows.Artifact(db, "board", "dressing_json", Dressing);
                boulderId = StoredDocumentRows.Boulder(db, """{"kind":"solid","id":1}""");
                db.Execute($"UPDATE boulder_style SET form = 'arceon' WHERE id = {boulderId}");
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 104);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(db.Execute<string>($"SELECT layout_json FROM composed_board WHERE id = {boardId}"))
                    .IsEqualTo(DressingCarried);
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(DressingCarried)
                    .Because("a form and a brush are restated where they stand, and a word inside a name is not");
                await Assert.That(db.Execute<string>($"SELECT form FROM boulder_style WHERE id = {boulderId}")).IsEqualTo("round");
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
