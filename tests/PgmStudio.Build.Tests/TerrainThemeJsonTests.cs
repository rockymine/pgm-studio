using System.Text.Json;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
namespace PgmStudio.Build.Tests;

/// <summary>
/// The theme JSON: a theme — including patterns and a nested team
/// tint — round-trips through the tagged-union serialization verbatim. Records with list fields don't compare
/// by value, so the round-trip oracle is canonical re-serialization (serialize ∘ deserialize ∘ serialize is a
/// fixed point) plus a spot check that the rebuilt graph resolves like the original.
/// </summary>
public sealed class TerrainThemeJsonTests
{
    [Test]
    public async Task Default_theme_round_trips()
    {
        var json = TerrainThemeJson.Serialize(TerrainTheme.Default);
        await Assert.That(TerrainThemeJson.Serialize(TerrainThemeJson.Deserialize(json))).IsEqualTo(json);
    }

    [Test]
    public async Task A_theme_of_patterns_round_trips_and_keeps_its_resolution()
    {
        var theme = TerrainTheme.Default with
        {
            // a 3-material wall-run, the last stripe a team tint
            Wall = new WallRunMaterial([
                new WallStripe(new SolidMaterial(Blocks.StainedClay, 14), 5),
                new WallStripe(new SolidMaterial(Blocks.QuartzBlock), 3),
                new WallStripe(new TeamTintedMaterial(Blocks.StainedClay, new SolidMaterial(Blocks.StainedClay, 8)), 5),
            ]),
            // a fractal-noise surface ramp
            Surface = TerrainTheme.Default.Surface with { Material = new NoiseMaterial(42u, 12, 4, [new SolidMaterial(Blocks.Grass), new SolidMaterial(Blocks.Dirt)]) },
            // a banded voronoi rim — a grid line over a fill, so the band depths round-trip too
            Rim = TerrainTheme.Default.Rim with { Material = new VoronoiMaterial(7u, 6,
            [
                new VoronoiBand(new SolidMaterial(Blocks.StainedClay, 15), 2),
                new VoronoiBand(new SolidMaterial(Blocks.QuartzBlock), 1),
                new VoronoiBand(new SolidMaterial(Blocks.Wool, 0), 1),
            ]) },
            Bedrock = BedrockSpec.TerrainRelative(4),
        };

        var json = TerrainThemeJson.Serialize(theme);
        var back = TerrainThemeJson.Deserialize(json);
        await Assert.That(TerrainThemeJson.Serialize(back)).IsEqualTo(json);   // canonical fixed point

        // the rebuilt graph resolves identically on a sample of each patterned bucket
        var wall = new BucketContext(3, 5, 9, TerrainBucket.Wall, 0, TeamData: 12, PerimeterArc: 7);
        var surf = new BucketContext(11, 8, 4, TerrainBucket.Surface, 1);
        var rimc = new BucketContext(2, 8, 6, TerrainBucket.Rim, 0);
        await Assert.That(back.Wall.Resolve(wall)).IsEqualTo(theme.Wall.Resolve(wall));
        await Assert.That(back.Surface.Material.Resolve(surf)).IsEqualTo(theme.Surface.Material.Resolve(surf));
        await Assert.That(back.Rim.Material.Resolve(rimc)).IsEqualTo(theme.Rim.Material.Resolve(rimc));
    }

    [Test]
    public async Task The_rim_edge_mode_is_a_word_on_the_wire()
    {
        var json = TerrainThemeJson.Serialize(TerrainTheme.Default with { RimEdges = RimEdges.Void });
        await Assert.That(json).Contains("\"rimEdges\":\"void\"");
        await Assert.That(TerrainThemeJson.Deserialize(json).RimEdges).IsEqualTo(RimEdges.Void);
    }

    [Test]
    public async Task A_theme_written_before_the_void_mode_keeps_the_rim_its_closed_flag_asked_for()
    {
        // `closed` was the two-value predecessor of `rimEdges`. A map that stored one must repaint the same way
        // it always did, so the old flag is still read when the theme names no mode of its own.
        var boundary = TerrainThemeJson.Serialize(TerrainTheme.Default)
            .Replace("\"rimEdges\":\"drop\"", "\"closed\":true");
        await Assert.That(TerrainThemeJson.Deserialize(boundary).RimEdges).IsEqualTo(RimEdges.Boundary);

        var drop = TerrainThemeJson.Serialize(TerrainTheme.Default)
            .Replace("\"rimEdges\":\"drop\"", "\"closed\":false");
        await Assert.That(TerrainThemeJson.Deserialize(drop).RimEdges).IsEqualTo(RimEdges.Drop);

        // A current theme is read by its own word, whatever a stale `closed` beside it says.
        var voidTheme = TerrainThemeJson.Serialize(TerrainTheme.Default with { RimEdges = RimEdges.Void });
        var both = "{\"closed\":true," + voidTheme[1..];
        await Assert.That(TerrainThemeJson.Deserialize(both).RimEdges).IsEqualTo(RimEdges.Void);
    }

    [Test]
    public async Task A_pattern_written_before_the_rise_stays_flat()
    {
        // The rise decides whether a pattern varies with depth, so a stored theme that never named one must
        // keep painting the columns it painted — an absent rise is 0, the plane, and not a repaint.
        var flat = TerrainThemeJson.DeserializeMaterial(
            "{\"kind\":\"voronoi\",\"seed\":1,\"cellSize\":8,\"bands\":[{\"material\":{\"kind\":\"solid\",\"id\":1},\"depth\":1}]}");
        await Assert.That(((VoronoiMaterial)flat).Rise).IsEqualTo(0);

        var risen = new NoiseMaterial(1u, 12, 2, [new SolidMaterial(1), new SolidMaterial(2)], Rise: 6);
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
        var theme = TerrainTheme.Default with { Wall = new LogCheckerMaterial(2, Blocks.Log2, 0) };
        var json = TerrainThemeJson.Serialize(theme);

        await Assert.That(json).Contains("\"kind\":\"logChecker\"");
        await Assert.That(TerrainThemeJson.Deserialize(json).Wall).IsEqualTo(theme.Wall);
        // The composer names it the same word the wire does. Contracts is not reachable from here (Minecraft
        // sits below it), so the string is spelled out — which is the thing that has to match anyway.
        await Assert.That(TerrainThemeParts.KindOf(theme.Wall)).IsEqualTo("logChecker");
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

    [Test]
    public async Task A_bucket_stated_with_no_material_is_the_document_s_fault()
    {
        // `rim` and `surface` take a band — {"material": …, "depth": N} — so a bare material at either leaves
        // the band's own material null. Unnamed here it reaches the painter a whole raster later as a null
        // dereference, which reads as the studio's fault rather than the document's.
        await Assert.That(() => TerrainThemeJson.Deserialize("""{"surface":{"kind":"solid","id":2,"data":0}}"""))
            .Throws<JsonException>();
        // An absent bucket keeps its default and is not a fault: every bucket has one.
        await Assert.That(TerrainThemeJson.Deserialize("{}")).IsEqualTo(TerrainTheme.Default);
    }

    [Test]
    public async Task A_bucket_that_is_off_needs_no_material()
    {
        var bare = TerrainThemeJson.Deserialize("""{"rim":{"enabled":false},"surface":{"enabled":false},"wall":null,"wallEnabled":false}""");

        await Assert.That(bare.Rim).IsEqualTo(TerrainTheme.Default.Rim with { Enabled = false });
        await Assert.That(bare.Surface).IsEqualTo(TerrainTheme.Default.Surface with { Enabled = false });
        await Assert.That(bare.Wall).IsEqualTo(TerrainTheme.Default.Wall);
        await Assert.That(() => TerrainThemeJson.Deserialize("""{"wall":null}""")).Throws<JsonException>();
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
