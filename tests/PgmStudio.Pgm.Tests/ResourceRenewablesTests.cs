using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Pgm.Tests;

/// <summary>Resource-block renewables (<see cref="ResourceRenewables"/>): only ore that sits inside a team
/// spawn earns a renewable — the spawns region is reused, and the ore it reports is what
/// <see cref="SpawnOreProtection"/> states the spawns' block protection over (only that ore breakable, only
/// the world replaces it). Ore scanned elsewhere is left as-is (ambiguous intent). The two calls are made
/// together here because the composer makes them together.</summary>
public sealed class ResourceRenewablesTests
{
    private static Region Rect(string id, int minX, int minZ, int maxX, int maxZ) => new()
    {
        Id = id, Type = "rectangle", MinX = minX, MinZ = minZ, MaxX = maxX, MaxZ = maxZ,
        Bounds2d = Rectangle.Spanning(minX, minZ, maxX, maxZ),
    };

    private static MapXml WithSpawns()
    {
        var m = new MapXml { Teams = [new Team { Id = "red-team" }, new Team { Id = "blue-team" }] };
        m.Regions["red-spawn"] = Rect("red-spawn", -10, -10, 10, 10);
        m.Regions["blue-spawn"] = Rect("blue-spawn", 20, -10, 40, 10);
        m.ApplyRules.Add(new ApplyRule { EnterFilter = "red-team", RegionId = "red-spawn", Message = "spawn" });
        m.ApplyRules.Add(new ApplyRule { BlockFilter = "never", RegionId = "red-spawn", Message = "spawn" });
        m.ApplyRules.Add(new ApplyRule { EnterFilter = "blue-team", RegionId = "blue-spawn", Message = "spawn" });
        m.ApplyRules.Add(new ApplyRule { BlockFilter = "never", RegionId = "blue-spawn", Message = "spawn" });
        return m;
    }

    // ── ore outside every spawn → no renewable, spawn protection untouched ──
    [Test]
    public async Task Ore_outside_spawns_gets_no_renewable()
    {
        var m = WithSpawns();
        SpawnOreProtection.State(m, ResourceRenewables.Apply(m, [("iron_block", 100, 8, 100), ("iron_block", 101, 8, 100)]));
        await Assert.That(m.Renewables.Count).IsEqualTo(0);
        await Assert.That(m.Filters.ContainsKey("only-iron")).IsFalse();
        await Assert.That(m.ApplyRules.Count(r => r.BlockFilter == "never")).IsEqualTo(2);   // spawn protection intact
    }

    // ── no spawns in the map → nothing to anchor a renewable to ──
    [Test]
    public async Task No_spawns_means_no_renewables()
    {
        var m = new MapXml();
        SpawnOreProtection.State(m, ResourceRenewables.Apply(m, [("iron_block", 0, 8, 0), ("iron_block", 1, 8, 0)]));
        await Assert.That(m.Renewables.Count).IsEqualTo(0);
    }

    // ── ore only touching a spawn from outside → no renewable, full protection stands ──
    [Test]
    [Arguments(10, 0)]
    [Arguments(0, 10)]
    public async Task Ore_past_the_far_edge_of_a_spawn_is_outside_it(int x, int z)
    {
        var m = WithSpawns();
        SpawnOreProtection.State(m, ResourceRenewables.Apply(m, [("iron_block", x, 8, z)]));
        await Assert.That(m.Renewables).IsEmpty();
        await Assert.That(m.ApplyRules.Count(r => r.BlockFilter == "never")).IsEqualTo(2);
    }

    [Test]
    public async Task Ore_in_the_last_block_of_a_spawn_is_inside_it()
    {
        var m = WithSpawns();
        SpawnOreProtection.State(m, ResourceRenewables.Apply(m, [("iron_block", 9, 8, 9)]));
        await Assert.That(m.Renewables.Count).IsEqualTo(1);
    }

    // ── ore in spawns → reuse spawns + relax protection ──
    [Test]
    public async Task Iron_in_spawns_reuses_spawns_and_relaxes_protection()
    {
        var m = WithSpawns();
        SpawnOreProtection.State(m, ResourceRenewables.Apply(m, [("iron_block", 0, 8, 0), ("iron_block", 30, 8, 0)]));

        await Assert.That(m.Regions["spawns"].Children).IsEquivalentTo(new[] { "red-spawn", "blue-spawn" });
        await Assert.That(m.ApplyRules.Any(r => r.BlockFilter == "never")).IsFalse();
        var relaxed = m.ApplyRules.Single(r => r.RegionId == "spawns");
        await Assert.That(relaxed.BlockBreakFilter).IsEqualTo("only-iron");
        await Assert.That(relaxed.BlockPlaceFilter).IsEqualTo("only-iron-cause-world");
        await Assert.That(m.ApplyRules.Count(r => r.EnterFilter.EndsWith("-team"))).IsEqualTo(2);   // enter rules survive
        await Assert.That(m.Filters["only-iron-cause-world"].Type).IsEqualTo("all");
        await Assert.That(m.Renewables.Single().RegionId).IsEqualTo("spawns");
    }

    // ── ore straddles spawn + elsewhere → only the in-spawn part renews (on spawns); the loose part is ignored ──
    [Test]
    public async Task Iron_partly_in_spawn_renews_only_the_spawn_part()
    {
        var m = WithSpawns();
        SpawnOreProtection.State(m, ResourceRenewables.Apply(m, [("iron_block", 0, 8, 0), ("iron_block", 100, 8, 100)]));   // one in red-spawn, one out

        await Assert.That(m.Renewables.Single().RegionId).IsEqualTo("spawns");
        await Assert.That(m.Regions.ContainsKey("iron-renewable")).IsFalse();   // no cluster region for the loose block
        await Assert.That(m.ApplyRules.Any(r => r.BlockFilter == "never")).IsFalse();
        await Assert.That(m.ApplyRules.Single(r => r.RegionId == "spawns").BlockBreakFilter).IsEqualTo("only-iron");
    }

    // ── multiple types: only the in-spawn ones renew; off-spawn types are ignored ──
    [Test]
    public async Task Only_in_spawn_resources_get_a_renewable_each()
    {
        var m = WithSpawns();
        SpawnOreProtection.State(m, ResourceRenewables.Apply(m,
        [
            ("iron_block", 0, 8, 0), ("iron_block", 30, 8, 0),         // both in spawns
            ("gold_block", 100, 8, 100),                               // middle → ignored
            ("diamond_block", -100, 8, -100),                          // middle → ignored
        ]));

        await Assert.That(m.Renewables.Count).IsEqualTo(1);
        await Assert.That(m.Renewables.Single().RenewFilter).IsEqualTo("only-iron");
        await Assert.That(m.Renewables.Single().RegionId).IsEqualTo("spawns");
        await Assert.That(m.Filters.ContainsKey("only-gold")).IsFalse();
        await Assert.That(m.Filters.ContainsKey("only-diamond")).IsFalse();
        // the relax mentions only the in-spawn ore (iron)
        await Assert.That(m.ApplyRules.Single(r => r.RegionId == "spawns").BlockBreakFilter).IsEqualTo("only-iron");

        // serializes + re-parses with the single renewable intact
        m.Name = "T"; m.Version = "1.0.0";
        var reparsed = PgmStudio.Pgm.Serializer.ToDict(PgmStudio.Pgm.MapParser.ParseXmlString(PgmStudio.Pgm.XmlWriter.ToXml(m)));
        await Assert.That(((List<object?>)reparsed["renewables"]!).Count).IsEqualTo(1);
    }

    // ── a plan-stamped cube standing in a spawn is ore in a spawn too ──
    [Test]
    public async Task An_iron_cube_stamped_inside_a_spawn_relaxes_the_protection()
    {
        // The plan path stamps its own cube and anchors the renewable on the cube's own region rather than
        // on the spawns union — but a cube standing inside a spawn is still behind the blanket deny, and a
        // renewable regrowing a block nobody may break is scenery.
        var m = WithSpawns();
        SpawnOreProtection.State(m, StructureRenewables.Apply(m, [ColumnRect.FromLast(-7, -7, -4, -4)]));   // inside red-spawn

        await Assert.That(m.Renewables.Single().RegionId).IsEqualTo("iron-cube-0");
        await Assert.That(m.ApplyRules.Any(r => r.BlockFilter == "never")).IsFalse();
        var stated = m.ApplyRules.Single(r => r.RegionId == "spawns");
        await Assert.That(stated.BlockBreakFilter).IsEqualTo("only-iron");
        await Assert.That(stated.BlockPlaceFilter).IsEqualTo("only-iron-cause-world");
        await Assert.That(stated.Message).IsEqualTo("You may not edit spawn!");
    }

    // ── the renewable's region covers the cube, its last row and column included ──
    [Test]
    public async Task An_iron_cube_regrows_in_every_column_it_stands_on()
    {
        var m = WithSpawns();
        var cube = ColumnRect.FromSize(100, 100, 4, 4);
        StructureRenewables.Apply(m, [cube]);

        await Assert.That(RegionSpan.Blocks(m.Regions["iron-cube-0"].Bounds2d!.Value)).IsEqualTo(cube);
    }

    // ── red-spawn covers blocks -10 to 9: a cube is ore in it from its first shared column on ──
    [Test]
    [Arguments(10, -2, false)]    // against its east side
    [Arguments(-14, -2, false)]   // against its west side
    [Arguments(10, 10, false)]    // corner to corner
    [Arguments(9, -2, true)]      // its first column inside
    [Arguments(-13, -2, true)]    // its last column inside
    public async Task An_iron_cube_is_ore_in_a_spawn_only_where_they_share_a_column(int minX, int minZ, bool inSpawn)
    {
        var ores = StructureRenewables.Apply(WithSpawns(), [ColumnRect.FromSize(minX, minZ, 4, 4)]);

        await Assert.That(ores.Count > 0).IsEqualTo(inSpawn);
    }

    // ── a cube outside every spawn is nobody's to protect, so the deny stands ──
    [Test]
    public async Task An_iron_cube_clear_of_the_spawns_leaves_the_protection_alone()
    {
        var m = WithSpawns();
        SpawnOreProtection.State(m, StructureRenewables.Apply(m, [ColumnRect.FromLast(100, 100, 103, 103)]));

        await Assert.That(m.Renewables.Single().RegionId).IsEqualTo("iron-cube-0");   // still renews
        await Assert.That(m.ApplyRules.Count(r => r.BlockFilter == "never")).IsEqualTo(2);   // nothing relaxed
    }
}
