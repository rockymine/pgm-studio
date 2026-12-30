using PgmStudio.World;
using System.Xml.Linq;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>A map that states starting points is played by everyone against everyone.</summary>
public sealed class StartsMapXmlTests
{
    private static List<StartIntent> Two => [new() { X = 2.5, Z = 2.5, Height = new Height.Absolute(8), Turn = 20 }, new() { X = 30.5, Z = 2.5, Height = new Height.Absolute(8), Turn = 90 }];

    private static XElement Root(MapIntent intent, Dictionary<string, object?>? doc = null)
    {
        doc ??= [];
        IntentGenerator.Apply(doc, intent);
        return XDocument.Parse(MapXmlFile.Write(doc, isIntent: true, intent, worldBlocks: null, resources: [])).Root!;
    }

    [Test]
    public async Task The_map_has_no_team_and_one_spawn_that_spreads_over_every_start()
    {
        var root = Root(new MapIntent { Starts = Two, MaxPlayers = 32, Meta = new MetaIntent { Name = "Alone" } });

        await Assert.That(root.Element("teams")).IsNull();
        await Assert.That(root.Element("players")!.ToString()).IsEqualTo("""<players max="32" colors="true" />""");
        var spawn = root.Element("spawns")!.Element("spawn")!;
        await Assert.That((spawn.Attribute("spread")!.Value, spawn.Attribute("team"), spawn.Element("regions")!.Elements().Count()))
            .IsEqualTo(("true", (XAttribute?)null, 2));
        await Assert.That(root.Elements("gamemode").Select(mode => mode.Value)).Contains(Gamemodes.Ffa);
        await Assert.That(root.Elements("gamemode").Select(mode => mode.Value)).DoesNotContain("tdm");
    }

    [Test]
    public async Task The_same_intent_applied_twice_states_each_start_once()
    {
        var intent = new MapIntent { Starts = Two };
        var doc = new Dictionary<string, object?>();
        Root(intent, doc);

        var again = Root(intent, doc);

        await Assert.That(again.Element("spawns")!.Element("spawn")!.Element("regions")!.Elements().Count()).IsEqualTo(2);
        await Assert.That(again.Element("regions")!.Elements("point").Count(point => point.Attribute("id")!.Value.StartsWith("start-"))).IsEqualTo(2);
    }

    [Test]
    public async Task A_map_changed_between_teams_and_starts_keeps_nothing_of_the_other()
    {
        var teams = new MapIntent
        {
            Teams = [new TeamDef { Id = "red", Color = "red" }],
            Spawns = [new SpawnIntent { Team = "red", X = 0, Z = 0, Height = new Height.Absolute(8) }],
        };
        var doc = new Dictionary<string, object?>();
        Root(teams, doc);

        var alone = Root(new MapIntent { Starts = Two }, doc);
        await Assert.That(alone.Element("spawns")!.Elements("spawn").Count()).IsEqualTo(1);
        await Assert.That(alone.Element("teams")).IsNull();

        var again = Root(teams, doc);
        await Assert.That(again.Element("spawns")!.Elements("spawn").Single().Attribute("team")!.Value).IsEqualTo("red-team");
        await Assert.That(again.Element("players")).IsNull();
    }

    [Test]
    public async Task Fall_damage_is_switched_off_and_on_again()
    {
        var doc = new Dictionary<string, object?>();

        await Assert.That(Root(new MapIntent { Starts = Two, FallDamage = false }, doc).Element("disabledamage")!.Value).IsEqualTo("fall");
        await Assert.That(Root(new MapIntent { Starts = Two }, doc).Element("disabledamage")).IsNotNull()
            .Because("an intent that says nothing leaves what the map has");
        await Assert.That(Root(new MapIntent { Starts = Two, FallDamage = true }, doc).Element("disabledamage")).IsNull();
    }

    [Test]
    public async Task The_symmetry_copies_a_start_and_one_on_its_own_image_stays_one()
    {
        var turned = SymmetryExpander.Expand(new MapIntent { Starts = Two, Symmetry = new Fold(FoldMode.Rot180) });
        await Assert.That(turned.Starts!.Count).IsEqualTo(4);
        await Assert.That(turned.Teams ?? []).IsEmpty();

        var centred = SymmetryExpander.Expand(new MapIntent
        {
            Starts = [new StartIntent { X = 0.5, Z = 0.5, Height = new Height.Absolute(8) }], Symmetry = new Fold(FoldMode.Rot90, CentreX: 0.5, CentreZ: 0.5),
        });
        await Assert.That(centred.Starts!.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Starts_beside_a_team_or_its_goal_are_refused()
    {
        var found = IntentCheck.Check(new MapIntent
        {
            Starts = Two,
            Teams = [new TeamDef { Id = "red", Color = "red" }],
            Destroyables = [new DestroyableIntent { Owner = "red" }],
        });

        await Assert.That(found.Where(finding => finding.Severity == Severity.Refusal).Select(finding => finding.Rule))
            .Contains(ExportRules.StartsWithTeams);
        await Assert.That(found.Select(finding => finding.Rule)).Contains(ExportRules.TeamGoalWithoutTeams);
        await Assert.That(found.Select(finding => finding.Rule)).DoesNotContain(ExportRules.NoSpawn);
    }
}
