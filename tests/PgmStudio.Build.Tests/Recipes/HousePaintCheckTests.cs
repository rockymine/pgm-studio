using PgmStudio.Build.Paint;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>What is said against a paint on the form it is laid over.</summary>
public sealed class HousePaintCheckTests
{
    private static readonly TerrainMaterial Masonry = new SolidMaterial(Blocks.StoneBricks);
    private static readonly TerrainMaterial Spruce = new SolidMaterial(Blocks.Planks, 1);
    private static readonly TerrainMaterial DarkOak = new SolidMaterial(Blocks.Planks, 5);

    private static readonly HouseStyle TwoStoreys = new() { Beams = 1, Storeys = [new Storey { Clear = 3 }, new Storey { Clear = 3 }] };

    private static TerrainMaterial Log(int wood) => new SolidMaterial(Blocks.Log, wood);

    private static TerrainMaterial Laid(int wood) => new LaidLogMaterial(Blocks.Log, wood);

    private static List<Finding> Said(string rule, HouseStyle style, params PaintRuleJson[] paint) =>
        [.. HousePaintCheck.Check(style, paint).Where(finding => finding.Rule == rule)];

    public static IEnumerable<string> SeededNames() => SeedFolder.Houses.Select(house => house.Name);

    [Test]
    [MethodDataSource(nameof(SeededNames))]
    public async Task Every_seeded_paint_passes_on_the_form_of_its_name(string name) =>
        await Assert.That(HousePaintCheck.Check(SeedFolder.House(name), SeedFolder.HousePaint(name))).IsEmpty();

    [Test]
    public async Task A_house_without_a_paint_is_answered_nothing() =>
        await Assert.That(HousePaintCheck.Check(TwoStoreys, null)).IsEmpty();

    // ── the frame ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Beam ends come out of the top course of a storey, course four over a floor with three clear.</summary>
    [Test]
    [Arguments(4, false)]
    [Arguments(2, true)]
    public async Task Beam_ends_ask_for_a_laid_log_on_their_own_course(int course, bool said)
    {
        var found = Said(HouseStyleRules.BeamsWithoutTimber, TwoStoreys, LaidHouse.Paint(Log(1), StampParts.Post, StampParts.Beam),
            LaidHouse.Paint(Masonry, StampParts.Wall), LaidHouse.Paint(Laid(1), course, course, StampParts.Wall));

        await Assert.That(found.Select(finding => (finding.Severity, finding.Field))).IsEquivalentTo(said ? [(Severity.Complaint, "paint[1].material")] : Array.Empty<(Severity, string?)>());
    }

    [Test]
    public async Task Beam_ends_left_in_oak_are_held_to_the_wall_they_come_out_of()
    {
        var found = Said(HouseStyleRules.BeamsWithoutTimber, TwoStoreys, LaidHouse.Paint(Masonry, StampParts.Wall));

        await Assert.That(found.Select(finding => finding.Field ?? "")).IsEquivalentTo(["paint[0].material"]);
    }

    [Test]
    public async Task A_head_course_in_a_laid_log_is_the_timber_of_the_beam_ends()
    {
        var headed = TwoStoreys with { Storeys = [.. TwoStoreys.Storeys.Select(storey => storey with { Head = true })] };

        await Assert.That(Said(HouseStyleRules.BeamsWithoutTimber, headed, LaidHouse.Paint(Log(1), StampParts.Post, StampParts.Beam),
            LaidHouse.Paint(Masonry, StampParts.Wall), LaidHouse.Paint(Laid(1), StampParts.Head))).IsEmpty();
    }

    [Test]
    public async Task A_house_without_beam_ends_or_without_a_storey_over_them_is_not_asked()
    {
        var paint = new[] { LaidHouse.Paint(Log(1), StampParts.Post, StampParts.Beam), LaidHouse.Paint(Masonry, StampParts.Wall) };

        await Assert.That(Said(HouseStyleRules.BeamsWithoutTimber, TwoStoreys with { Beams = 0 }, paint)).IsEmpty();
        await Assert.That(Said(HouseStyleRules.BeamsWithoutTimber, TwoStoreys with { Storeys = [new Storey()] }, paint)).IsEmpty();
    }

    [Test]
    [Arguments(0, 0, 0, 0)]
    [Arguments(1, 0, 0, 1)]
    [Arguments(0, 0, 1, 1)]
    public async Task The_posts_the_beam_ends_and_their_course_are_one_wood(int post, int beam, int course, int said) =>
        await Assert.That(Said(HouseStyleRules.PartMaterial, TwoStoreys, LaidHouse.Paint(Log(post), StampParts.Post), LaidHouse.Paint(Log(beam), StampParts.Beam),
            LaidHouse.Paint(Laid(course), StampParts.Wall)).Count).IsEqualTo(said);

    [Test]
    public async Task Beam_ends_beside_posts_that_are_no_log_are_a_complaint()
    {
        var found = Said(HouseStyleRules.BeamsWithoutPosts, TwoStoreys, LaidHouse.Paint(Laid(1), StampParts.Wall), LaidHouse.Paint(Log(1), StampParts.Beam),
            LaidHouse.Paint(Masonry, StampParts.Post)).Single();

        await Assert.That(found.Field).IsEqualTo("paint[2].material");
        await Assert.That(found.Message).Contains("stone brick");
    }

    // ── walls and gables ─────────────────────────────────────────────────────────────────────────────

    [Test]
    [Arguments(1, true)]
    [Arguments(4, false)]
    public async Task A_laid_log_is_a_complaint_as_the_first_course_only(int course, bool said) =>
        await Assert.That(Said(HouseStyleRules.LogAtTheFoot, new HouseStyle(), LaidHouse.Paint(Laid(1), course, course, StampParts.Wall)).Count).IsEqualTo(said ? 1 : 0);

    [Test]
    public async Task A_band_by_height_is_read_at_the_course_it_lies_on()
    {
        var bands = new BandedMaterial(new BandStack([new Band(Laid(1), 1), new Band(Masonry, 4)])) { Axis = BandAxis.Height, From = 1 };

        await Assert.That(Said(HouseStyleRules.LogAtTheFoot, new HouseStyle(), LaidHouse.Paint(bands, StampParts.Wall)).Count).IsEqualTo(1);
        await Assert.That(Said(HouseStyleRules.LogAtTheFoot, new HouseStyle(), LaidHouse.Paint(bands with { From = 0 }, StampParts.Wall))).IsEmpty();
    }

    [Test]
    [Arguments(3, true)]
    [Arguments(1, false)]
    public async Task A_wall_checkered_in_the_log_of_its_posts_is_a_complaint(int wood, bool said)
    {
        foreach (var checker in new TerrainMaterial[] { new LogCheckerMaterial(1, Blocks.Log, wood), new CheckerMaterial(1, Log(wood), Spruce) })
            await Assert.That(Said(HouseStyleRules.CheckerInPostWood, new HouseStyle(), LaidHouse.Paint(Log(3), StampParts.Post),
                LaidHouse.Paint(checker, StampParts.Wall)).Count).IsEqualTo(said ? 1 : 0);
    }

    [Test]
    [Arguments(RoofForm.Gable, true)]
    [Arguments(RoofForm.Saltbox, true)]
    [Arguments(RoofForm.Hip, false)]
    [Arguments(RoofForm.Flat, false)]
    public async Task A_gable_in_the_block_of_its_verge_is_a_complaint_where_the_roof_has_one(RoofForm form, bool said)
    {
        var style = new HouseStyle { Roof = new RoofStyle { Form = form } };

        await Assert.That(Said(HouseStyleRules.GableAsVerge, style, LaidHouse.Paint(DarkOak, StampParts.Verge, StampParts.Gable)).Count).IsEqualTo(said ? 1 : 0);
        await Assert.That(Said(HouseStyleRules.GableAsVerge, style, LaidHouse.Paint(DarkOak, StampParts.Verge), LaidHouse.Paint(Spruce, StampParts.Gable))).IsEmpty();
    }

    // ── floors ───────────────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task A_floor_of_air_is_a_complaint_over_another_storey_only()
    {
        var bare = LaidHouse.Paint(new SolidMaterial(Blocks.Air), StampParts.Floor);

        await Assert.That(Said(HouseStyleRules.FloorlessStorey, TwoStoreys, bare).Count).IsEqualTo(1);
        await Assert.That(Said(HouseStyleRules.FloorlessStorey, new HouseStyle(), bare)).IsEmpty();
    }

    [Test]
    [Arguments(3, 1, 4, true)]
    [Arguments(2, 0, 48, true)]
    [Arguments(5, 0, 4, false)]
    public async Task A_floor_checkered_in_a_dirt_block_and_cobblestone_is_a_complaint(int id, int data, int cobble, bool said)
    {
        var checker = new CheckerMaterial(1, new SolidMaterial(cobble), new SolidMaterial(id, data));

        await Assert.That(Said(HouseStyleRules.DirtAndCobbleFloor, new HouseStyle(), LaidHouse.Paint(checker, StampParts.Floor)).Count).IsEqualTo(said ? 1 : 0);
        await Assert.That(Said(HouseStyleRules.DirtAndCobbleFloor, new HouseStyle(), LaidHouse.Paint(checker, StampParts.Wall))).IsEmpty();
    }

    // ── blocks no house is painted in ────────────────────────────────────────────────────────────────

    [Test]
    [Arguments(HouseStyleRules.OreMaterial, 15, 0, StampParts.Post, true)]
    [Arguments(HouseStyleRules.SurfacingWall, 2, 0, StampParts.Wall, true)]
    [Arguments(HouseStyleRules.SurfacingWall, 3, 2, StampParts.Gable, true)]
    [Arguments(HouseStyleRules.SurfacingWall, 110, 0, StampParts.Head, true)]
    [Arguments(HouseStyleRules.SurfacingWall, 60, 0, StampParts.Wall, true)]
    [Arguments(HouseStyleRules.SurfacingWall, 12, 0, StampParts.Wall, false)]
    [Arguments(HouseStyleRules.SurfacingWall, 13, 0, StampParts.Wall, false)]
    [Arguments(HouseStyleRules.SurfacingWall, 3, 1, StampParts.Wall, false)]
    [Arguments(HouseStyleRules.SnowAndIce, 78, 0, StampParts.Wall, true)]
    [Arguments(HouseStyleRules.SnowAndIce, 79, 0, StampParts.Wall, true)]
    [Arguments(HouseStyleRules.SnowAndIce, 80, 0, StampParts.Roof, true)]
    [Arguments(HouseStyleRules.SnowAndIce, 174, 0, StampParts.Canopy, true)]
    [Arguments(HouseStyleRules.SnowAndIce, 155, 0, StampParts.Wall, false)]
    [Arguments(HouseStyleRules.GlowstoneLight, 89, 0, StampParts.Inlay, true)]
    [Arguments(HouseStyleRules.RoofMaterial, 2, 0, StampParts.Roof, true)]
    [Arguments(HouseStyleRules.RoofMaterial, 17, 1, StampParts.Verge, true)]
    [Arguments(HouseStyleRules.RoofMaterial, 98, 0, StampParts.Canopy, false)]
    public async Task A_block_no_part_like_it_is_laid_in_is_a_complaint(string rule, int id, int data, string part, bool said)
    {
        var found = Said(rule, new HouseStyle(), LaidHouse.Paint(new SolidMaterial(id, data), part));

        await Assert.That(found.Select(finding => (finding.Severity, finding.Field)).Distinct()).IsEquivalentTo(said ? [(Severity.Complaint, "paint[0].material")] : Array.Empty<(Severity, string?)>());
    }

    [Test]
    public async Task A_roof_is_laid_in_one_block_and_a_laid_log_is_one()
    {
        await Assert.That(Said(HouseStyleRules.RoofMaterial, new HouseStyle(), LaidHouse.Paint(Laid(1), StampParts.Roof, StampParts.Verge))).IsEmpty();
        await Assert.That(Said(HouseStyleRules.RoofMaterial, new HouseStyle(), LaidHouse.Paint(new CheckerMaterial(1, Masonry, Spruce), StampParts.Roof))).IsNotEmpty();
    }

    [Test]
    public async Task A_stripe_inside_a_pattern_is_read_as_well()
    {
        var striped = new WallRunMaterial([new WallStripe(Spruce, 2), new WallStripe(new SolidMaterial(Blocks.Mycelium), 1)]);

        await Assert.That(Said(HouseStyleRules.SurfacingWall, new HouseStyle(), LaidHouse.Paint(striped, StampParts.Wall))).IsNotEmpty();
    }
}
