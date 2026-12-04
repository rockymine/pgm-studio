using LinqToDB.Data;
using PgmStudio.Migrations;

namespace PgmStudio.Data.Tests;

/// <summary>
/// <c>M0099</c> renames the three library course tables to <c>*_band</c>, their <c>height</c> to <c>thickness</c>
/// and <c>room_style.storeys</c> to <c>storey_count</c>: every row is where it was with the values it held, its
/// ordinals among them, the keys still hold, and nothing is left under an old name. Rolls the schema back and
/// forward, so it runs apart from every other database test.
/// </summary>
[NotInParallel]
public sealed class LibraryPartBandsMigrationTests
{
    private static readonly string[] Owners = ["room", "roof", "storey"];

    [Test]
    public async Task Every_course_row_is_a_band_row_with_its_values()
    {
        await TestDb.ResetSchemaAsync();
        SchemaMigrator.MigrateDown(TestDb.ConnectionString, 98);
        try
        {
            var before = new Dictionary<string, List<string>>();
            long house;
            await using (var db = TestDb.Connect())
            {
                db.Execute("INSERT INTO style (name, kind, params_json, created_at) VALUES ('stone', 'solid', '{}', NOW())");
                var style = db.Execute<long>("SELECT LAST_INSERT_ID()");
                db.Execute("INSERT INTO room_style (name, storeys, created_at) VALUES ('tower', 3, NOW())");
                house = db.Execute<long>("SELECT LAST_INSERT_ID()");
                db.Execute("INSERT INTO room_style (name, created_at) VALUES ('hut', NOW())");
                db.Execute("INSERT INTO roof_style (name, pitch, created_at) VALUES ('gable', 2, NOW())");
                var roof = db.Execute<long>("SELECT LAST_INSERT_ID()");
                db.Execute("INSERT INTO storey_style (name, created_at) VALUES ('hall', NOW())");
                var storey = db.Execute<long>("SELECT LAST_INSERT_ID()");

                db.Execute($"INSERT INTO room_style_course (room_style_id, part, ordinal, style_id, height) VALUES "
                           + $"({house}, 'wall', 0, {style}, 3), ({house}, 'wall', 1, {style}, 1), ({house}, 'floor', 0, {style}, 2)");
                db.Execute($"INSERT INTO room_style_course (room_style_id, part, ordinal, block_id, block_data, block_laid, height) "
                           + $"VALUES ({house}, 'post', 0, 17, 1, 1, 1)");
                db.Execute($"INSERT INTO roof_style_course (roof_style_id, part, ordinal, style_id, height) VALUES ({roof}, 'roof', 0, {style}, 4)");
                db.Execute($"INSERT INTO storey_style_course (storey_style_id, part, ordinal, style_id, height) VALUES "
                           + $"({storey}, 'wall', 0, {style}, 5), ({storey}, 'wall', 1, {style}, 2)");

                foreach (var owner in Owners) before[owner] = Rows(db, $"{owner}_style_course", owner, "height");
            }

            SchemaMigrator.MigrateUp(TestDb.ConnectionString, 99);

            await using (var db = TestDb.Connect())
            {
                foreach (var owner in Owners)
                {
                    await Assert.That(Rows(db, $"{owner}_style_band", owner, "thickness")).IsEquivalentTo(before[owner])
                        .Because($"every {owner} row keeps its id, part, ordinal, material and size");
                    await Assert.That(Tables(db, $"{owner}_style_course")).IsEqualTo(0L);
                }
                await Assert.That(before["room"].Count).IsEqualTo(4);

                var counts = db.Query(row => (Name: row.GetString(0), Count: row.GetInt32(1)),
                    "SELECT name, storey_count FROM room_style").ToDictionary(row => row.Name, row => row.Count);
                await Assert.That(counts).IsEquivalentTo(new Dictionary<string, int> { ["tower"] = 3, ["hut"] = 1 });
                await Assert.That(db.Execute<long>("SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = DATABASE() "
                                                   + "AND table_name = 'room_style' AND column_name = 'storeys'")).IsEqualTo(0L);

                db.Execute($"DELETE FROM room_style WHERE id = {house}");
                await Assert.That(db.Execute<long>("SELECT COUNT(*) FROM room_style_band")).IsEqualTo(0L)
                    .Because("a house's bands still leave with it");
            }
        }
        finally
        {
            SchemaMigrator.MigrateUp(TestDb.ConnectionString);
        }
    }

    private static List<string> Rows(DataConnection db, string table, string owner, string size) =>
        [.. db.Query(row => string.Join('|', Enumerable.Range(0, row.FieldCount).Select(at => row.IsDBNull(at) ? "null" : $"{row.GetValue(at)}")),
            $"SELECT id, {owner}_style_id, part, ordinal, style_id, block_id, block_data, block_laid, {size} FROM {table} ORDER BY id")];

    private static long Tables(DataConnection db, string table) =>
        db.Execute<long>("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = @name",
            new DataParameter("name", table));
}
