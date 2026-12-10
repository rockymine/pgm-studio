using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0105</c> carries every layer stating <c>kind: made</c> to a layer naming its thing, states each thing once
/// under <c>things</c> as a schematic, and takes <c>kind</c> and <c>part_of</c> off every other layer, a refinement's
/// added storeys with them. Rolls the schema back and forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class LayersNameTheirThingMigrationTests
{
    private const string Layout = """
        {"setup":{"mirror_mode":"none"},"layers":[
          {"id":"ground","kind":"ground","base_y":0,"layout":{"shapes":[]}},
          {"id":"top","kind":"made","part_of":"balloon","base_y":40,"layout":{"shapes":[]}},
          {"id":"basket","base_y":24,"kind":"made","part_of":"balloon","layout":{"shapes":[]}},
          {"id":"statue","base_y":8,"kind":"made","layout":{"shapes":[]}},
          {"id":"deck","base_y":20,"layout":{"shapes":[]},"kind":"ground","part_of":"x"}]}
        """;

    private const string LayoutCarried = """
        {"things":[{"id":"balloon","kind":"schematic"},{"id":"statue","kind":"schematic"}],"setup":{"mirror_mode":"none"},"layers":[
          {"id":"ground","base_y":0,"layout":{"shapes":[]}},
          {"id":"top","thing":"balloon","base_y":40,"layout":{"shapes":[]}},
          {"id":"basket","base_y":24,"thing":"balloon","layout":{"shapes":[]}},
          {"id":"statue","base_y":8,"thing":"statue","layout":{"shapes":[]}},
          {"id":"deck","base_y":20,"layout":{"shapes":[]}}]}
        """;

    private const string Refinement = """{"addLayers":[{"id":"vault","base_y":0,"kind":"made","shapes":[]}]}""";

    private const string RefinementCarried =
        """{"things":[{"id":"vault","kind":"schematic"}],"addLayers":[{"id":"vault","base_y":0,"thing":"vault","shapes":[]}]}""";

    private const string Plain = """{"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[]}}]}""";

    [Test]
    public async Task Every_stored_document_is_carried_and_a_plain_one_is_left_byte_for_byte()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 104);
        try
        {
            long boardId, artifactId, plainId;
            await using (var db = TestDb.Connect())
            {
                boardId = StoredDocumentRows.Board(db, Layout);
                artifactId = StoredDocumentRows.Artifact(db, "board", "refinement_json", Refinement);
                plainId = StoredDocumentRows.Artifact(db, "plain", "layout_json", Plain);
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 105);

            await using (var db = TestDb.Connect())
            {
                await Assert.That(db.Execute<string>($"SELECT layout_json FROM composed_board WHERE id = {boardId}"))
                    .IsEqualTo(LayoutCarried);
                await Assert.That(StoredDocumentRows.Data(db, artifactId)).IsEqualTo(RefinementCarried);
                await Assert.That(StoredDocumentRows.Data(db, plainId)).IsEqualTo(Plain)
                    .Because("a layer stating neither word is left as it was");
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }
}
