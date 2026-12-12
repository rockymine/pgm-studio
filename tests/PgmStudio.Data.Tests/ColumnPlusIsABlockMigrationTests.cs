using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0107</c> restates every stored destroyable of the style <c>column-plus</c> as a <c>block</c> of 3 by 3 by 3,
/// keeps a size one already states, and leaves every other byte as it was. Rolls the schema back and forward, so
/// it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class ColumnPlusIsABlockMigrationTests
{
    private const string Board = """
        {"placements":{"destroyables":[{"id":"m1","style":"column-plus","materials":"ender stone"},{"id":"m2","style":"cube-3"}]},"name":"column-plus"}
        """;

    private const string BoardCarried = """
        {"placements":{"destroyables":[{"size":{"width":3,"height":3,"depth":3},"id":"m1","style":"block","materials":"ender stone"},{"id":"m2","style":"cube-3"}]},"name":"column-plus"}
        """;

    private const string Intent = """
        {"destroyables":[{"id":"red","style" : "column-plus","size":{"width":3,"height":5,"depth":3}}]}
        """;

    private const string IntentCarried = """
        {"destroyables":[{"id":"red","style" : "block","size":{"width":3,"height":5,"depth":3}}]}
        """;

    [Test]
    public async Task Every_stored_column_plus_is_a_block_of_its_size_and_nothing_else_changes()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 106);
        try
        {
            long boardId, artifactId;
            await using (var db = TestDb.Connect())
            {
                boardId = StoredDocumentRows.Board(db, Board);
                artifactId = StoredDocumentRows.Artifact(db, "board", "intent_json", Intent);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 107);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(db.Execute<string>($"SELECT layout_json FROM composed_board WHERE id = {boardId}"))
                    .IsEqualTo(BoardCarried);
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(IntentCarried)
                    .Because("a stated size is the size the block keeps");
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
