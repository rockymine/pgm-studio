using PgmStudio.World;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests;

using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;

/// <summary>
/// End-to-end proof for the declarative generator + XML export: a full intent → generated document →
/// <c>map.xml</c> (Deserializer.FromDict → XmlWriter.ToXml) → re-parsed. If the generated map survives
/// the XML round-trip with its teams/spawns/wools/kit intact, it's a real PGM document.
/// </summary>
public sealed class IntentXmlExportTests
{
    private static Dict BaseDoc() => new()
    {
        ["regions"] = new Dict(), ["filters"] = new Dict(),
        ["spawns"] = new List<object?>(), ["apply_rules"] = new List<object?>(),
        ["wools"] = new List<object?>(), ["spawners"] = new List<object?>(), ["kits"] = new List<object?>(),
        ["teams"] = new List<object?>(),
    };

    private static MapIntent FullIntent() => new()
    {
        Meta = new MetaIntent { Name = "Test Map", Created = "2026-08-25" },
        Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
        MaxPlayers = 12,
        Spawns =
        [
            new SpawnIntent { Team = "red-team", X = 100, Z = 50, Height = new Height.Absolute(12), Protection = [new Rectangle(90, 40, 110, 60)] },
            new SpawnIntent { Team = "blue-team", X = -100, Z = -50, Height = new Height.Absolute(12), Protection = [new Rectangle(-110, -60, -90, -40)] },
        ],
        Observer = new ObserverIntent { X = 0, Z = 0, Height = new Height.Absolute(60), Turn = 180 },
        Build = new BuildIntent { MaxHeight = 30, Areas = [new Rectangle(0, 0, 50, 50), new Rectangle(-50, -50, 0, 0)] },
        Wools =
        [
            new WoolIntent { Owner = "red-team", Protection = [new Rectangle(95, 45, 105, 55)], Spawn = WoolSpawnIntent.At(new Pt(100.5, 13, 50.5)),
                Monuments = [new MonumentIntent { Team = "blue-team", Location = new(-100, 13, -50) }] },
            new WoolIntent { Owner = "blue-team", Protection = [new Rectangle(-105, -55, -95, -45)], Spawn = WoolSpawnIntent.At(new Pt(-100.5, 13, -50.5)),
                Monuments = [new MonumentIntent { Team = "red-team", Location = new(100, 13, 50) }] },
        ],
    };

    [Test]
    public async Task Generated_map_exports_to_wellformed_pgm_xml()
    {
        var doc = BaseDoc();
        IntentGenerator.Apply(doc, FullIntent());

        var xml = XmlWriter.ToXml(Deserializer.FromDict(doc));
        await Assert.That(xml).Contains("proto=\"1.5.1\"");
        await Assert.That(xml).Contains("<version>1.0</version>");
        await Assert.That(xml).Contains("<kits>");
        // The phase is the studio's word for a map it authored; the date is the one the intent stated. Both
        // stand between the objective and the includes, where docs/pgm/template.xml puts them.
        await Assert.That(xml).Contains("<phase>development</phase>");
        await Assert.That(xml).Contains("<created>2026-08-25</created>");
        await Assert.That(xml.IndexOf("<created>", StringComparison.Ordinal))
            .IsGreaterThan(xml.IndexOf("<objective>", StringComparison.Ordinal));
        await Assert.That(xml.IndexOf("<phase>", StringComparison.Ordinal))
            .IsLessThan(xml.IndexOf("<teams", StringComparison.Ordinal));
        // the observer (<default>) spawn is emitted with its yaw (team spawns here have yaw 0 → omitted)
        await Assert.That(xml).Contains("<default");
        await Assert.That(xml).Contains("yaw=\"180\"");

        // spawn protection: damage immunity for the first seconds of a life, and nothing to take it away again
        await Assert.That(xml).Contains("<effect duration=\"5s\" amplifier=\"100\">damage resistance</effect>");
        await Assert.That(xml).DoesNotContain("force=\"true\"");
        await Assert.That(xml).DoesNotContain("not-spawns");

        // a team's own id is its filter: no <team> filter restates one
        await Assert.That(xml).Contains("<apply enter=\"red-team\"");
        await Assert.That(xml).DoesNotContain("only-red");

        // the spawn kit empties the inventory before it fills it — once
        await Assert.That(xml.Split("<clear/>").Length - 1).IsEqualTo(1);
        await Assert.That(xml.IndexOf("<clear/>", StringComparison.Ordinal))
            .IsGreaterThan(xml.IndexOf("<kit id=\"spawn-kit\">", StringComparison.Ordinal));

        // re-parse the generated XML — proves it's well-formed and PGM-parseable
        var reparsed = Serializer.ToDict(MapParser.ParseXmlString(xml));
        await Assert.That(((List<object?>)reparsed["teams"]!).Count).IsEqualTo(2);
        await Assert.That(((List<object?>)reparsed["spawns"]!).Count).IsEqualTo(2);
        await Assert.That(((List<object?>)reparsed["wools"]!).Count).IsEqualTo(2);
        await Assert.That(((List<object?>)reparsed["spawners"]!).Count).IsEqualTo(2);
        // two teams, one wool each: the objective line counts per team, so it reads singular
        await Assert.That(reparsed["objective"]).IsEqualTo("Capture the wool!");
        // build void enforcement survived
        await Assert.That(((Dict)reparsed["regions"]!).ContainsKey("not-build-area")).IsTrue();
    }

    /// <summary>A union gathers two regions or more. One region is stated as itself: a union of one is the
    /// same region under a second name, and every rule over it reads as though there were several.</summary>
    [Test]
    public async Task No_generated_union_holds_a_single_region()
    {
        foreach (var intent in new[] { FullIntent(), OneTeamDefendsOneRoom() })
        {
            var doc = BaseDoc();
            IntentGenerator.Apply(doc, intent);
            var map = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(doc)));
            var singles = map.Regions.Values.Where(r => r.Type == "union" && (r.Children?.Count ?? 0) < 2)
                .Select(r => r.Id).ToList();
            await Assert.That(singles).IsEmpty();
        }
    }

    /// <summary>One protected spawn and one wool room: the rules are stated on the room and the spawn
    /// themselves, and the monument is still folded out of the spawn's block protection.</summary>
    [Test]
    public async Task A_single_room_and_spawn_carry_their_rules_directly()
    {
        var doc = BaseDoc();
        IntentGenerator.Apply(doc, OneTeamDefendsOneRoom());
        var map = Deserializer.FromDict(doc);

        await Assert.That(map.ApplyRules.Where(r => r.EnterFilter == "not-red").Select(r => r.RegionId))
            .IsEquivalentTo(new[] { "red-wool" });
        await Assert.That(map.ApplyRules.Single(r => r.EnterFilter == "red-team").RegionId).IsEqualTo("red-spawn");
        var spawns = map.Regions["spawns"];
        await Assert.That(spawns.Type).IsEqualTo("complement");
        await Assert.That(spawns.Children!).IsEquivalentTo(new[] { "red-spawn", "red-blue-monument" });
        await Assert.That(map.ApplyRules.Single(r => r.BlockFilter == "never").RegionId).IsEqualTo("spawns");
    }

    private static MapIntent OneTeamDefendsOneRoom() => new()
    {
        Meta = new MetaIntent { Name = "One" },
        Teams = [new TeamDef { Id = "red", Name = "Red", Color = "red" }, new TeamDef { Id = "blue", Name = "Blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = 10, Z = 10, Height = new Height.Absolute(12), Protection = [new Rectangle(0, 0, 20, 20)] }],
        Wools = [new WoolIntent { Owner = "red", Protection = [new Rectangle(5, 5, 15, 15)], Spawn = WoolSpawnIntent.At(new Pt(10.5, 13, 10.5)),
            Monuments = [new MonumentIntent { Team = "blue", Location = new(10, 13, 2) }] }],
    };

    [Test]
    public async Task Multi_rect_protection_and_room_survive_the_xml_round_trip_as_unions()
    {
        var doc = BaseDoc();
        var intent = new MapIntent
        {
            Meta = new MetaIntent { Name = "Multi" },
            Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
            Spawns =
            [
                new SpawnIntent { Team = "red-team", X = 100, Z = 50, Height = new Height.Absolute(12), Protection = [new Rectangle(90, 40, 110, 60), new Rectangle(110, 45, 120, 55)] },
                new SpawnIntent { Team = "blue-team", X = -100, Z = -50, Height = new Height.Absolute(12), Protection = [new Rectangle(-110, -60, -90, -40), new Rectangle(-120, -55, -110, -45)] },
            ],
            Wools =
            [
                new WoolIntent { Owner = "red-team", Color = "red", Protection = [new Rectangle(95, 45, 105, 55), new Rectangle(105, 47, 112, 53)], Spawn = WoolSpawnIntent.At(new Pt(100.5, 13, 50.5)),
                    Monuments = [new MonumentIntent { Team = "blue-team", Location = new(-100, 13, -50) }] },
            ],
        };
        IntentGenerator.Apply(doc, intent);

        var xml = XmlWriter.ToXml(Deserializer.FromDict(doc));
        var regions = (Dict)Serializer.ToDict(MapParser.ParseXmlString(xml))["regions"]!;

        var prot = (Dict)regions["red-spawn"]!;
        await Assert.That(prot["type"]).IsEqualTo("union");
        await Assert.That(((List<object?>)prot["children"]!).Cast<string>()).IsEquivalentTo(new[] { "red-spawn-1", "red-spawn-2" });

        var room = (Dict)regions["red-wool"]!;
        await Assert.That(room["type"]).IsEqualTo("union");
        await Assert.That(((List<object?>)room["children"]!).Cast<string>()).IsEquivalentTo(new[] { "red-wool-1", "red-wool-2" });
        await Assert.That(regions.ContainsKey("blue-spawn-2")).IsTrue();   // orbit-filled partner's second rect
    }

    [Test]
    public async Task Build_holes_survive_the_xml_round_trip_as_a_complement()
    {
        var doc = BaseDoc();
        var intent = new MapIntent
        {
            Meta = new MetaIntent { Name = "Holey" },
            Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
            Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 10, Height = new Height.Absolute(12) }, new SpawnIntent { Team = "blue-team", X = -10, Z = -10, Height = new Height.Absolute(12) }],
            Build = new BuildIntent { Mode = BuildModes.Void, Areas = [new Rectangle(0, 0, 50, 50), new Rectangle(-50, -50, 0, 0)], Holes = [new Rectangle(10, 10, 20, 20)] },
        };
        IntentGenerator.Apply(doc, intent);

        var xml = XmlWriter.ToXml(Deserializer.FromDict(doc));
        var reparsed = Serializer.ToDict(MapParser.ParseXmlString(xml));
        var regions = (Dict)reparsed["regions"]!;

        var comp = (Dict)regions["buildable"]!;
        await Assert.That(comp["type"]).IsEqualTo("complement");
        await Assert.That(((List<object?>)comp["children"]!).Cast<string>().First()).IsEqualTo("build-area");
        await Assert.That(regions.ContainsKey("build-hole-1")).IsTrue();
        await Assert.That(((List<object?>)((Dict)regions["not-build-area"]!)["children"]!).Single()).IsEqualTo("buildable");
    }

    [Test]
    public async Task The_void_rule_is_the_only_one_and_survives_the_xml_round_trip()
    {
        // A worked example: what a board says about the void is one rule over not-build-area, the shape
        // docs/pgm/template.xml writes. Nothing scoped wider rides beside it, because PGM stops at the
        // first apply rule that decides and a wider one would decide inside the buildable region too.
        var doc = BaseDoc();
        var intent = new MapIntent
        {
            Meta = new MetaIntent { Name = "Permanent Void" },
            Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
            Spawns = [new SpawnIntent { Team = "red-team", X = 10, Z = 10, Height = new Height.Absolute(12) }, new SpawnIntent { Team = "blue-team", X = -10, Z = -10, Height = new Height.Absolute(12) }],
            Build = new BuildIntent { Mode = BuildModes.Void, Areas = [new Rectangle(-2, 58, 2, 62)] },
        };
        IntentGenerator.Apply(doc, intent);

        var xml = XmlWriter.ToXml(Deserializer.FromDict(doc));
        await Assert.That(xml).Contains("region=\"not-build-area\"");
        await Assert.That(xml).DoesNotContain("void-enforcement-area");
        await Assert.That(xml).DoesNotContain("deny(void)");

        // re-parse — proves it is well-formed and PGM-parseable
        var reparsed = Serializer.ToDict(MapParser.ParseXmlString(xml));
        var regions = (Dict)reparsed["regions"]!;
        await Assert.That(((Dict)regions["not-build-area"]!)["type"]).IsEqualTo("negative");
        var rules = (List<object?>)reparsed["apply_rules"]!;
        var voidRules = rules.OfType<Dict>().Where(r => r.GetValueOrDefault("message") as string == "You may not edit the void!").ToList();
        await Assert.That(voidRules.Count).IsEqualTo(1);
        await Assert.That(voidRules.Single()["region"]).IsEqualTo("not-build-area");
    }

    [Test]
    public async Task A_team_id_says_team_while_every_other_id_keeps_the_bare_colour()
    {
        // An intent whose team ids are bare colours — what the plan compiler emits. The document's own team
        // ids take the -team suffix, and so does every reference to them (the spawn link, the team filter's
        // the enter rule naming it as a filter, the wool's owner, its monument). Region and filter ids are named
        // from the slug, so they are untouched: `red-spawn-point`, `not-red`, `red-wool` read the same either way.
        var doc = BaseDoc();
        IntentGenerator.Apply(doc, new MapIntent
        {
            Meta = new MetaIntent { Name = "Bare" },
            Teams = [new TeamDef { Id = "red", Name = "Red", Color = "red" }, new TeamDef { Id = "blue", Name = "Blue", Color = "blue" }],
            Spawns = [new SpawnIntent { Team = "red", X = 10, Z = 10, Height = new Height.Absolute(12), Protection = [new Rectangle(0, 0, 20, 20)] }],
            Wools = [new WoolIntent { Owner = "red", Protection = [new Rectangle(5, 5, 15, 15)], Spawn = WoolSpawnIntent.At(new Pt(10.5, 13, 10.5)),
                Monuments = [new MonumentIntent { Team = "blue", Location = new(-10, 13, -10) }] }],
        });

        var xml = XmlWriter.ToXml(Deserializer.FromDict(doc));
        await Assert.That(xml).Contains("<team id=\"red-team\" color=\"red\"");
        await Assert.That(xml).Contains("<spawn team=\"red-team\"");
        await Assert.That(xml).Contains("<apply enter=\"red-team\" region=\"red-spawn\"");
        await Assert.That(xml).Contains("<filter id=\"red-team\"/>");
        // A <wool> is written once per capturing team, so its `team` is the monument's, not the owner's.
        await Assert.That(xml).Contains("<wool team=\"blue-team\" color=\"red\"");
        await Assert.That(xml).Contains("id=\"red-spawn-point\"");
        await Assert.That(xml).Contains("id=\"red-wool\"");

        // Re-parsing agrees: the team the spawn names is a team the map declares.
        var map = MapParser.ParseXmlString(xml);
        await Assert.That(map.Teams.Select(t => t.Id)).Contains("red-team");
        await Assert.That(map.Spawns.Select(s => s.Team)).Contains("red-team");
    }
}
