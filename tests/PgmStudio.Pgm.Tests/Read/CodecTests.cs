using System.Xml.Linq;
using PgmStudio.Pgm;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Synthetic codec tests (no real game files — the 350-map corpus harness lives in
/// tools/PgmStudio.RoundTrip). Covers parsing, wool grouping, id-ref invariants, the
/// built-in filters, coordinate edge cases, and both round-trip checks on a small map.
/// </summary>
public sealed class CodecTests
{
    private const string SampleXml = """
        <?xml version="1.0"?>
        <map proto="1.4.0">
          <name>Test Map</name>
          <version>1.0.0</version>
          <objective>Capture the wool</objective>
          <teams>
            <team id="red-team" color="red" max="8">Red</team>
            <team id="blue-team" color="blue" max="8">Blue</team>
          </teams>
          <kits><kit id="spawn-kit"><item slot="0" material="DIAMOND_SWORD" enchantment="DAMAGE_ALL:2"/></kit></kits>
          <spawns>
            <spawn team="red-team" kit="spawn-kit" region="red-spawn" yaw="90"/>
            <default><cylinder id="obs" base="0,60,0" radius="1"/></default>
          </spawns>
          <wools team="red-team">
            <wool color="red" location="10,20,30"><monument><block>1,2,3</block></monument></wool>
          </wools>
          <wools team="blue-team">
            <wool color="red" location="10,20,30"><monument><block>4,5,6</block></monument></wool>
          </wools>
          <filters>
            <team id="only-red">red-team</team>
            <all id="red-and-alive"><filter id="only-red"/><alive/></all>
          </filters>
          <regions>
            <cuboid id="red-spawn" min="0,0,0" max="5,5,5"/>
            <union id="bases"><region id="red-spawn"/><cuboid id="blue-spawn" min="10,0,10" max="15,5,15"/></union>
            <apply block="never" region="bases" message="no"/>
          </regions>
          <maxbuildheight>128</maxbuildheight>
        </map>
        """;

    private static MapXml Parse() => MapParser.ParseXmlString(SampleXml);

    [Test]
    public async Task Parses_core_fields()
    {
        var m = Parse();
        await Assert.That(m.Name).IsEqualTo("Test Map");
        await Assert.That(m.DeclaredGamemode).IsEmpty();          // the sample declares no <gamemode>
        await Assert.That(m.Gamemodes).IsEquivalentTo(new[] { "ctw" });   // derived from its <wools>
        await Assert.That(m.MaxBuildHeight).IsEqualTo(128);
        await Assert.That(m.Teams.Select(t => t.Id)).Contains("red-team");
        await Assert.That(m.Teams.Select(t => t.Id)).Contains("blue-team");
        await Assert.That(m.Spawns.Count).IsEqualTo(1);
        await Assert.That(m.ObserverSpawn).IsNotNull();
    }

    /// <summary>A map's own words for when it was made and how finished it is survive the codec: parsed off
    /// the XML, carried through the dict, and written back. Neither is invented for a map that states
    /// neither — the sample above has no <c>&lt;created&gt;</c> and no <c>&lt;phase&gt;</c>, and gets none
    /// back.</summary>
    [Test]
    public async Task Created_and_phase_round_trip_and_are_never_invented()
    {
        var bare = XmlWriter.ToXml(Parse());
        await Assert.That(bare).DoesNotContain("<created>");
        await Assert.That(bare).DoesNotContain("<phase>");

        var stated = SampleXml.Replace("<objective>Capture the wool</objective>",
            "<objective>Capture the wool</objective>\n  <created>2026-08-25</created>\n  <phase>development</phase>");
        var parsed = MapParser.ParseXmlString(stated);
        await Assert.That(parsed.Created).IsEqualTo("2026-08-25");
        await Assert.That(parsed.Phase).IsEqualTo("development");

        var written = XmlWriter.ToXml(Deserializer.FromDict(Serializer.ToDict(parsed)));
        await Assert.That(written).Contains("<created>2026-08-25</created>");
        await Assert.That(written).Contains("<phase>development</phase>");
    }

    [Test]
    public async Task Wools_group_by_colour_with_one_monument_per_team()
    {
        var d = Serializer.ToDict(Parse());
        var wools = (List<object?>)d["wools"]!;
        await Assert.That(wools.Count).IsEqualTo(1);             // one colour group ("red")
        var group = (Dict)wools[0]!;
        await Assert.That(group["id"]).IsEqualTo("red");
        var monuments = (List<object?>)group["monuments"]!;
        await Assert.That(monuments.Count).IsEqualTo(2);        // red-team + blue-team
        var monIds = monuments.Select(mo => (string)((Dict)mo!)["id"]!).ToList();
        await Assert.That(monIds).Contains("red-red-team");
        await Assert.That(monIds).Contains("red-blue-team");
    }

    [Test]
    public async Task A_wools_defending_team_is_the_one_no_monument_names()
    {
        // `map.xml` states a wool's capturing team and nothing else, one <wool> per monument, so the team
        // whose room it stands in survives the read only by being inferred: the team left over once the
        // monuments have named theirs. Every reader of a wool's owner — the traversability verdict, the kit
        // budget, the export gate — reads this key.
        const string ctw = """
            <?xml version="1.0"?>
            <map proto="1.4.0">
              <name>Two Rooms</name>
              <teams>
                <team id="red-team" color="red" max="8">Red</team>
                <team id="blue-team" color="blue" max="8">Blue</team>
              </teams>
              <wools team="blue-team">
                <wool color="red" location="10,20,30"><monument><block>1,2,3</block></monument></wool>
              </wools>
              <wools team="red-team">
                <wool color="blue" location="-10,20,-30"><monument><block>4,5,6</block></monument></wool>
              </wools>
            </map>
            """;

        var groups = ((List<object?>)Serializer.ToDict(MapParser.ParseXmlString(ctw))["wools"]!)
            .Cast<Dict>().ToDictionary(group => (string)group["color"]!, group => group["team"]);

        await Assert.That(groups["red"]).IsEqualTo("red-team");     // blue-team captures it, red defends it
        await Assert.That(groups["blue"]).IsEqualTo("blue-team");
    }

    [Test]
    public async Task A_wool_every_team_captures_names_no_defender()
    {
        // Both teams hold a monument for the sample's one colour, so no team is left over and the wool has no
        // single defender — stated as null rather than guessed at.
        var group = (Dict)((List<object?>)Serializer.ToDict(Parse())["wools"]!)[0]!;
        await Assert.That(group["team"]).IsNull();
    }

    [Test]
    public async Task Builtin_filters_are_always_present()
    {
        var m = Parse();
        await Assert.That(m.Filters.ContainsKey("never")).IsTrue();
        await Assert.That(m.Filters.ContainsKey("always")).IsTrue();
        await Assert.That(m.Filters.ContainsKey("only-red")).IsTrue();
        await Assert.That(m.Filters.ContainsKey("red-and-alive")).IsTrue();
    }

    [Test]
    public async Task Composite_children_are_string_id_refs()
    {
        var d = Serializer.ToDict(Parse());
        var regions = (Dict)d["regions"]!;
        var bases = (Dict)regions["bases"]!;
        var children = (List<object?>)bases["children"]!;
        await Assert.That(children).Contains("red-spawn");
        await Assert.That(children).Contains("blue-spawn");
    }

    [Test]
    public async Task Json_round_trip_is_idempotent()
    {
        var d1 = Serializer.ToDict(Parse());
        var d2 = Serializer.ToDict(Deserializer.FromDict(d1));
        await Assert.That(JsonTree.DeepEquals(JsonTree.Canonical(d1), JsonTree.Canonical(d2))).IsTrue();
    }

    [Test]
    public async Task Xml_re_parse_preserves_named_ids_and_counts()
    {
        var m1 = Parse();
        var m3 = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(Serializer.ToDict(m1))));

        await Assert.That(NamedRegionIds(m3)).IsEquivalentTo(NamedRegionIds(m1));
        await Assert.That(NamedFilterIds(m3)).IsEquivalentTo(NamedFilterIds(m1));
        await Assert.That(m3.Teams.Select(t => t.Id).ToList()).IsEquivalentTo(m1.Teams.Select(t => t.Id).ToList());
        await Assert.That(m3.ApplyRules.Count).IsEqualTo(m1.ApplyRules.Count);
        await Assert.That(m3.Spawns.Count).IsEqualTo(m1.Spawns.Count);
        await Assert.That(m3.Wools.Select(w => $"{w.Team}/{w.Color}").OrderBy(x => x).ToList())
            .IsEquivalentTo(m1.Wools.Select(w => $"{w.Team}/{w.Color}").OrderBy(x => x).ToList());
    }

    [Test]
    public async Task Coordinates_handle_infinity_and_template_variables()
    {
        var m = MapParser.ParseXmlString("""
            <?xml version="1.0"?>
            <map proto="1.4.0"><name>c</name><version>1</version><objective>o</objective>
            <regions>
              <cuboid id="inf-box" min="-oo,${y},0" max="oo,10,10"/>
            </regions></map>
            """);
        var box = m.Regions["inf-box"];
        await Assert.That(double.IsNegativeInfinity(box.MinX!.Value)).IsTrue();
        await Assert.That(box.MinY).IsNull();                    // ${y} template variable → null
        await Assert.That(double.IsPositiveInfinity(box.MaxX!.Value)).IsTrue();

        // serializer encodes ±inf as "oo"/"-oo" and null as null
        var d = Serializer.ToDict(m);
        var min = (Dict)((Dict)((Dict)d["regions"]!)["inf-box"]!)["min"]!;
        await Assert.That(min["x"]).IsEqualTo("-oo");
        await Assert.That(min["y"]).IsNull();
    }

    // ── author name ──────────────────────────────────────────────────────────
    // The studio caches a resolved Mojang username on the author; uuid stays canonical. The doc
    // dict must carry `name`, but only when set — map.xml has no names, so emitting it
    // unconditionally would break the corpus round-trip parity (tools/PgmStudio.RoundTrip).

    [Test]
    public async Task Author_name_round_trips_through_the_doc_dict()
    {
        var m = Parse();
        m.Authors = [new Author { Uuid = "069a79f4-44e9-4726-a5be-fca90e38aaf5", Role = "author", Name = "Notch", Contribution = "design" }];

        var doc = Serializer.ToDict(m);
        var encoded = (Dict)((List<object?>)doc["authors"]!)[0]!;
        await Assert.That(encoded["name"]).IsEqualTo("Notch");

        var back = Deserializer.FromDict(doc).Authors[0];
        await Assert.That(back.Uuid).IsEqualTo("069a79f4-44e9-4726-a5be-fca90e38aaf5");
        await Assert.That(back.Name).IsEqualTo("Notch");
        await Assert.That(back.Role).IsEqualTo("author");
        await Assert.That(back.Contribution).IsEqualTo("design");
    }

    [Test]
    public async Task Author_without_a_name_omits_the_name_key()   // map.xml round-trip parity guard
    {
        var m = Parse();
        m.Authors = [new Author { Uuid = "069a79f4-44e9-4726-a5be-fca90e38aaf5", Role = "author" }];

        var encoded = (Dict)((List<object?>)Serializer.ToDict(m)["authors"]!)[0]!;
        await Assert.That(encoded.ContainsKey("name")).IsFalse();
    }

    // A map with no destroyables encodes to exactly the shape it always did — the objective keys appear
    // only when the map carries one.
    [Test]
    public async Task The_objective_keys_are_absent_from_a_map_that_has_none()
    {
        var d = Serializer.ToDict(Parse());
        await Assert.That(d.ContainsKey("destroyables")).IsFalse();
        await Assert.That(d.ContainsKey("modes")).IsFalse();
    }

    [Test]
    public async Task Destroyables_and_modes_survive_the_json_round_trip()
    {
        var m = Parse();
        m.Modes = [new ObjectiveMode { Id = "mode-beacon", Name = "`bBEACON", After = "25m", Material = "beacon", ShowBefore = "30s" }];
        m.Destroyables =
        [
            new Destroyable { Id = "green-hill", Name = "Hill Monument", Owner = "green", RegionId = "red-spawn",
                              Materials = "obsidian", Completion = 0.9, Modes = ["mode-beacon"] },
            new Destroyable { Id = "red-monu", Name = "monu", Owner = "red", RegionId = "red-spawn",
                              Materials = "stained glass", Completion = 0.0, Show = false, ModeChanges = true },
        ];

        var back = Deserializer.FromDict(Serializer.ToDict(m));

        await Assert.That(back.Modes.Single().ShowBefore).IsEqualTo("30s");
        var hill = back.Destroyables[0];
        await Assert.That(hill.Owner).IsEqualTo("green");
        await Assert.That(hill.Completion).IsEqualTo(0.9);
        await Assert.That(hill.Show).IsTrue();
        await Assert.That(hill.Modes).IsEquivalentTo(new[] { "mode-beacon" });
        var phantom = back.Destroyables[1];
        await Assert.That(phantom.Show).IsFalse();
        await Assert.That(phantom.ModeChanges).IsTrue();
        await Assert.That(phantom.Modes).IsNull();
        await Assert.That(JsonTree.DeepEquals(
            JsonTree.Canonical(Serializer.ToDict(m)), JsonTree.Canonical(Serializer.ToDict(back)))).IsTrue();
    }

    private static List<string> NamedRegionIds(MapXml m) => m.Regions.Keys.Where(k => !k.Contains("__")).OrderBy(x => x).ToList();
    private static List<string> NamedFilterIds(MapXml m) => m.Filters.Keys.Where(k => !k.Contains("__")).OrderBy(x => x).ToList();

    [Test]
    public async Task A_spawner_stating_its_regions_as_elements_is_read_and_written_back()
    {
        // PGM takes a spawner's regions as attributes or as child elements; cyril writes them as elements.
        var parsed = MapParser.ParseXmlString(
            """<?xml version="1.0"?><map proto="1.4.0"><name>m</name><version>1</version><objective>o</objective>"""
            + """<spawners><spawner delay="3s"><spawn-region><point>-18.5,12.1,-30</point></spawn-region>"""
            + """<player-region><cylinder base="-20,7,-32" radius="3" height="6"/></player-region>"""
            + """<item damage="14" material="wool"/></spawner></spawners></map>""");

        var spawner = parsed.Spawners.Single();
        await Assert.That(parsed.Regions.ContainsKey(spawner.SpawnRegion)).IsTrue();
        await Assert.That(parsed.Regions.ContainsKey(spawner.PlayerRegion)).IsTrue();

        var again = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(Serializer.ToDict(parsed))));
        await Assert.That(again.Spawners.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_region_a_spawner_states_in_place_is_written_in_place()
    {
        var parsed = MapParser.ParseXmlString("""
            <map proto="1.5.0"><name>m</name><version>1</version><objective>o</objective>
            <spawners><spawner delay="8s">
                <spawn-region><point>0.5,10,0.5</point></spawn-region>
                <player-region><cylinder base="0,8,0" radius="5" height="4"/></player-region>
                <item material="golden apple"/>
            </spawner></spawners></map>
            """);
        var spawner = XElement.Parse(XmlWriter.ToXml(Deserializer.FromDict(Serializer.ToDict(parsed)))).Element("spawners")!.Element("spawner")!;

        await Assert.That(spawner.Element("spawn-region")?.Element("point")?.Value).IsEqualTo("0.5,10,0.5");
        await Assert.That((string?)spawner.Element("player-region")?.Element("cylinder")?.Attribute("radius")).IsEqualTo("5");
    }
}
