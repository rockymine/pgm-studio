using System.Text.Json;
using LinqToDB;
using LinqToDB.Async;
using PgmStudio.Data.Map;
using PgmStudio.Data.Schema;
using PgmStudio.Import;
using PgmStudio.Pgm;

namespace PgmStudio.Import.Tests;

/// <summary>
/// Integration test: import a synthetic map's xml_data.json into MariaDB and verify the
/// entity rows (counts, wool grouping, JSON column content). The parquet feature path is
/// covered end-to-end by the corpus importer run (src/PgmStudio.Import over the output dir).
/// </summary>
[NotInParallel]
public sealed class ImporterTests
{
    private const string SampleXml = """
        <?xml version="1.0"?>
        <map proto="1.4.0">
          <name>Synthetic</name><version>1.0.0</version><objective>ctw</objective>
          <teams>
            <team id="red-team" color="red" max="8">Red</team>
            <team id="blue-team" color="blue" max="8">Blue</team>
          </teams>
          <wools team="red-team"><wool color="red" location="10,20,30"><monument><block>1,2,3</block></monument></wool></wools>
          <wools team="blue-team"><wool color="red" location="10,20,30"><monument><block>4,5,6</block></monument></wool></wools>
          <filters><team id="only-red">red-team</team></filters>
          <regions>
            <cuboid id="red-spawn" min="0,0,0" max="5,5,5"/>
            <union id="bases"><region id="red-spawn"/><cuboid id="blue-spawn" min="10,0,10" max="15,5,15"/></union>
          </regions>
        </map>
        """;

    [Test]
    public async Task Imports_synthetic_map_into_entity_rows()
    {
        await TestDb.ResetSchemaAsync();
        var m = MapParser.ParseXmlString(SampleXml);

        var dir = Path.Combine(Path.GetTempPath(), "pgm-import-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dir, "xml_data.json"),
                JsonSerializer.Serialize(Serializer.ToDict(m)));

            await using var db = TestDb.Connect();
            await new MapImporter(db, new MapArtifactStore(db)).ImportDirAsync("synthetic", dir);

            var map = await db.Maps.FirstOrDefaultAsync(x => x.Slug == "synthetic");
            await Assert.That(map).IsNotNull();
            await Assert.That(map!.Name).IsEqualTo("Synthetic");

            await Assert.That(await db.Regions.CountAsync(r => r.MapId == map.Id)).IsEqualTo(m.Regions.Count);
            await Assert.That(await db.Filters.CountAsync(f => f.MapId == map.Id)).IsEqualTo(m.Filters.Count);
            await Assert.That(await db.Teams.CountAsync(t => t.MapId == map.Id)).IsEqualTo(2);

            // wools group by colour → one "red" wool row with two monuments (red-team + blue-team)
            var wools = await db.Wools.Where(w => w.MapId == map.Id).ToListAsync();
            await Assert.That(wools.Count).IsEqualTo(1);
            await Assert.That(wools[0].WoolKey).IsEqualTo("red");
            await Assert.That(await db.Monuments.CountAsync(mo => mo.WoolId == wools[0].Id)).IsEqualTo(2);

            // a cuboid region's coords_json round-trips its min/max
            var cuboid = await db.Regions.FirstOrDefaultAsync(r => r.MapId == map.Id && r.RegionKey == "red-spawn");
            await Assert.That(cuboid).IsNotNull();
            await Assert.That(cuboid!.Type).IsEqualTo("cuboid");
            using var coords = JsonDocument.Parse(cuboid.CoordsJson!);
            await Assert.That(coords.RootElement.GetProperty("max").GetProperty("x").GetDouble()).IsEqualTo(5d);

            // the union's children are stored as id refs
            var union = await db.Regions.FirstOrDefaultAsync(r => r.MapId == map.Id && r.RegionKey == "bases");
            using var children = JsonDocument.Parse(union!.ChildRefIdsJson!);
            await Assert.That(children.RootElement.GetArrayLength()).IsEqualTo(2);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    /// <summary>An import that fails part way leaves the map it would have replaced.</summary>
    [Test]
    public async Task An_import_that_fails_leaves_the_map_it_would_replace()
    {
        await TestDb.ResetSchemaAsync();
        var dir = Path.Combine(Path.GetTempPath(), "pgm-import-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dir, "xml_data.json"),
                JsonSerializer.Serialize(Serializer.ToDict(MapParser.ParseXmlString(SampleXml))));
            await using var db = TestDb.Connect();
            var importer = new MapImporter(db, new MapArtifactStore(db));
            await importer.ImportDirAsync("synthetic", dir);
            var before = await db.Maps.SingleAsync();

            // A feature file that is no parquet fails the import after the old map's row is gone.
            await File.WriteAllTextAsync(Path.Combine(dir, "wools.parquet"), "not parquet");
            await Assert.That(async () => await importer.ImportDirAsync("synthetic", dir)).Throws<Exception>();

            await Assert.That((await db.Maps.SingleAsync()).Id).IsEqualTo(before.Id);
            await Assert.That(await db.Teams.CountAsync(team => team.MapId == before.Id)).IsEqualTo(2);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
