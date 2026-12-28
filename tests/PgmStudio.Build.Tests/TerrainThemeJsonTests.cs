using System.Text.Json;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
namespace PgmStudio.Build.Tests;

/// <summary>How a theme and its materials are read from JSON and written.</summary>
public sealed class TerrainThemeJsonTests
{
    [Test]
    public async Task A_theme_is_its_list_of_rules_and_reads_back_as_written()
    {
        const string json = """{"paint":[{"id":"fill","material":{"kind":"solid","id":1}},{"id":"top","masks":[{"kind":"depth","to":2}],"material":{"kind":"solid","id":2}}]}""";
        var theme = TerrainThemeJson.Deserialize(json, out var unread);

        await Assert.That(theme.Paint.Select(rule => rule.Id)).IsEquivalentTo(new[] { "fill", "top" });
        await Assert.That(unread).IsEmpty();
        await Assert.That(TerrainThemeJson.Deserialize(TerrainThemeJson.Serialize(theme)).Paint[1].Masks!.Single().To).IsEqualTo(2);
    }

    [Test]
    [Arguments("""{}""")]
    [Arguments("""{"fill":{"kind":"solid","id":1}}""")]
    [Arguments("""{"paint":{"id":"fill"}}""")]
    [Arguments("""[]""")]
    public async Task A_theme_without_a_list_of_rules_is_refused(string json)
        => await Assert.That(() => TerrainThemeJson.Deserialize(json)).Throws<JsonException>();

    [Test]
    public async Task A_field_no_rule_has_is_named_where_it_stands()
    {
        TerrainThemeJson.Deserialize("""{"bedrock":1,"paint":[{"id":"fill","deep":2,"material":{"kind":"solid","id":1,"colour":3}}]}""", out var unread);

        await Assert.That(unread).IsEquivalentTo(new[] { "bedrock", "paint[0].deep", "paint[0].material.colour" });
    }

    [Test]
    public async Task Patterns_of_every_shape_round_trip_and_keep_their_resolution()
    {
        TerrainMaterial[] patterns =
        [
            new WallRunMaterial([new WallStripe(new SolidMaterial(Blocks.StainedClay, 14), 5), new WallStripe(new TeamTintedMaterial(Blocks.StainedClay, new SolidMaterial(Blocks.StainedClay, 8)), 5)]),
            new PlainStops(42u, 12, 4, [new SolidMaterial(Blocks.Grass), new SolidMaterial(Blocks.Dirt)]),
            new VoronoiBands(7u, 6, [new VoronoiBand(new SolidMaterial(Blocks.StainedClay, 15), 2), new VoronoiBand(new SolidMaterial(Blocks.QuartzBlock), 1)]),
        ];
        var at = new MaterialContext(3, 5, 9, false, 0, TeamData: 12, PerimeterArc: 7);
        foreach (var pattern in patterns)
        {
            var back = TerrainThemeJson.DeserializeMaterial(TerrainThemeJson.Serialize(pattern));
            await Assert.That(TerrainThemeJson.Serialize(back)).IsEqualTo(TerrainThemeJson.Serialize(pattern));
            await Assert.That(back.Resolve(at)).IsEqualTo(pattern.Resolve(at));
        }
    }

    [Test]
    public async Task A_pattern_written_before_the_rise_stays_flat()
    {
        // The rise decides whether a pattern varies with depth, so a stored theme that never named one must
        // keep painting the columns it painted — an absent rise is 0, the plane, and not a repaint.
        var flat = TerrainThemeJson.DeserializeMaterial(
            "{\"kind\":\"voronoi\",\"seed\":1,\"cellSize\":8,\"bands\":[{\"material\":{\"kind\":\"solid\",\"id\":1},\"depth\":1}]}");
        await Assert.That(((VoronoiBands)flat).Rise).IsEqualTo(0);

        var risen = new PlainStops(1u, 12, 2, [new SolidMaterial(1), new SolidMaterial(2)], Rise: 6);
        var json = TerrainThemeJson.Serialize(risen);
        await Assert.That(json).Contains("\"rise\":6");
        await Assert.That(TerrainThemeJson.DeserializeMaterial(json)).IsEqualTo((TerrainMaterial)risen);
    }

    [Test]
    public async Task Material_carries_its_kind_discriminator()
    {
        var json = TerrainThemeJson.Serialize(new WallRunMaterial([new WallStripe(new SolidMaterial(1), 2)]));
        await Assert.That(json).Contains("\"kind\":\"wallRun\"");
        await Assert.That(json).Contains("\"kind\":\"solid\"");   // the nested stripe material tags too
    }

    [Test]
    public async Task A_log_checkerboard_round_trips_with_its_log_and_its_square()
    {
        // One block and a square size on the wire — no second material, because the two squares are the same
        // log turned two ways.
        var logs = new LogCheckerMaterial(2, Blocks.Log2, 0);
        var json = TerrainThemeJson.Serialize(logs);

        await Assert.That(json).Contains("\"kind\":\"logChecker\"");
        await Assert.That(TerrainThemeJson.DeserializeMaterial(json)).IsEqualTo((TerrainMaterial)logs);
        // The composer names it the same word the wire does. Contracts is not reachable from here (Minecraft
        // sits below it), so the string is spelled out — which is the thing that has to match anyway.
        await Assert.That(Materials.KindOf(logs)).IsEqualTo("logChecker");
    }

    [Test]
    public async Task A_material_reads_the_same_wherever_its_kind_sits()
    {
        // Key order carries no meaning in JSON, so a document reordered by a formatter or a re-serializer has
        // to say what it said before. Both spellings, and the tell that this is a real check: they differ.
        const string first = """{"kind":"solid","id":98,"data":0}""";
        const string last = """{"id":98,"data":0,"kind":"solid"}""";
        await Assert.That(first).IsNotEqualTo(last);
        await Assert.That(TerrainThemeJson.DeserializeMaterial(last))
            .IsEqualTo(TerrainThemeJson.DeserializeMaterial(first));
    }

    /// <summary>A height stack that follows the ground carries <c>follow</c> and <c>reach</c> on the wire
    /// and reads them back with nothing left over; a level stack writes neither, so every stack already stored
    /// reads and writes exactly as it did.</summary>
    [Test]
    public async Task Follow_and_reach_are_written_only_by_a_stack_that_follows()
    {
        var bands = new BandStack([new Band(new SolidMaterial(Blocks.HardenedClay), 3),
                                   new Band(new SolidMaterial(Blocks.StainedClay, 1), 2)]);
        var following = new BandedMaterial(bands, BandAxis.Height, From: -40, Follow: 100, Reach: 24);
        var json = TerrainThemeJson.Serialize(following);
        await Assert.That(json).Contains("\"follow\":100");
        await Assert.That(json).Contains("\"reach\":24");

        var back = TerrainThemeJson.DeserializeMaterial(json, out var unread);
        await Assert.That(unread).IsEmpty();
        await Assert.That(TerrainThemeJson.Serialize(back)).IsEqualTo(json);

        var level = TerrainThemeJson.Serialize(new BandedMaterial(bands, BandAxis.Height, From: 12));
        await Assert.That(level).DoesNotContain("follow");
        await Assert.That(level).DoesNotContain("reach");
    }

    /// <summary>A stack that dips and folds writes <c>dip</c> as the array <c>[east, south]</c> and
    /// <c>fold</c> as a number, reads both back with nothing left over, and a stack stating neither writes
    /// neither.</summary>
    [Test]
    public async Task Dip_and_fold_round_trip_and_are_written_only_when_stated()
    {
        var bands = new BandStack([new Band(new SolidMaterial(Blocks.HardenedClay), 3),
                                   new Band(new SolidMaterial(Blocks.StainedClay, 1), 2)]);
        var bent = new BandedMaterial(bands, BandAxis.Height, From: -8, Dip: new BedDip(0.5, -0.25), Fold: 3.5);
        var json = TerrainThemeJson.Serialize(bent);
        await Assert.That(json).Contains("\"dip\":[0.5,-0.25]");
        await Assert.That(json).Contains("\"fold\":3.5");

        var back = TerrainThemeJson.DeserializeMaterial(json, out var unread);
        await Assert.That(unread).IsEmpty();
        await Assert.That(back).IsEqualTo(bent);
        await Assert.That(TerrainThemeJson.Serialize(back)).IsEqualTo(json);

        var level = TerrainThemeJson.Serialize(new BandedMaterial(bands, BandAxis.Height, From: 12));
        await Assert.That(level).DoesNotContain("dip");
        await Assert.That(level).DoesNotContain("fold");
    }

    /// <summary>A height stack stating a dip and a fold parses and reads both back.</summary>
    [Test]
    public async Task The_documented_leaning_stack_parses()
    {
        const string Example = """
            {"kind":"banded","axis":"height","from":-8,"follow":60,"reach":24,"dip":[0.25,-0.1],"fold":3,
             "beyond":{"kind":"solid","id":172,"data":0},
             "stack":{"ending":"handOver","bands":[
               {"material":{"kind":"solid","id":172,"data":0},"thickness":3},
               {"material":{"kind":"solid","id":159,"data":1},"thickness":2},
               {"material":{"kind":"solid","id":172,"data":0},"thickness":2},
               {"material":{"kind":"solid","id":159,"data":12},"thickness":1}]}}
            """;
        var material = (BandedMaterial)TerrainThemeJson.DeserializeMaterial(Example, out var unread);
        await Assert.That(unread).IsEmpty();
        await Assert.That(material.Dip).IsEqualTo(new BedDip(0.25, -0.1));
        await Assert.That(material.Fold).IsEqualTo(3.0);
        await Assert.That(material.Follow).IsEqualTo(60);
    }

    /// <summary>A dip is two numbers; any other shape is a fault of the document, named at the read.</summary>
    [Test]
    [Arguments("""{"kind":"banded","axis":"height","dip":[1],"stack":{"bands":[]}}""")]
    [Arguments("""{"kind":"banded","axis":"height","dip":[1,2,3],"stack":{"bands":[]}}""")]
    [Arguments("""{"kind":"banded","axis":"height","dip":{"x":1,"z":2},"stack":{"bands":[]}}""")]
    public async Task A_dip_that_is_not_two_numbers_is_refused(string json)
        => await Assert.That(() => TerrainThemeJson.DeserializeMaterial(json)).Throws<JsonException>();
}
