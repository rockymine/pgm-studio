using PgmStudio.Build.Paint;
using PgmStudio.Build.Place;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>What is said against the form of a house, whatever it is painted in.</summary>
public sealed class HouseStyleValidationTests
{
    private static List<Finding> Said(HouseStyle style, string rule) => [.. HouseStyleValidation.Check(style).Where(finding => finding.Rule == rule)];

    public static IEnumerable<string> SeededNames() => SeedFolder.Houses.Select(house => house.Name);

    [Test]
    [MethodDataSource(nameof(SeededNames))]
    public async Task Every_seeded_form_passes(string name) =>
        await Assert.That(HouseStyleValidation.Check(SeedFolder.House(name))).IsEmpty();

    [Test]
    public async Task A_spawn_with_a_stair_lattice_or_a_slab_band_window_is_allowed()
    {
        foreach (var windows in new[] { WindowStyle.Lattice, WindowStyle.Band })
            await Assert.That(HouseStyleValidation.Check(HouseStyle.Spawn with { Storeys = [HouseStyle.Spawn.Storeys[0] with { Windows = windows }] })).IsEmpty();
    }

    [Test]
    [Arguments("""{"storeys":[{"clear":17}]}""", "storeys[0].clear")]
    [Arguments("""{"storeys":[{"clear":2}]}""", "storeys[0].clear")]
    [Arguments("""{"storeys":[{"windows":{"spacing":-1}}]}""", "storeys[0].windows.spacing")]
    [Arguments("""{"roof":{"overhang":20000}}""", "roof.overhang")]
    [Arguments("""{"roof":{"gableWindows":{"width":9}}}""", "roof.gableWindows.width")]
    [Arguments("""{"porch":{"depth":9}}""", "porch.depth")]
    [Arguments("""{"doorway":{"width":0}}""", "doorway.width")]
    [Arguments("""{"beams":-5}""", "beams")]
    [Arguments("""{"foundation":{"depth":17}}""", "foundation.depth")]
    public async Task A_size_beyond_its_limits_is_refused(string form, string field)
    {
        var findings = HouseStyleValidation.Check(HouseStyleJson.Deserialize(form));

        await Assert.That(findings.Refuses).IsTrue();
        await Assert.That(findings.Select(finding => finding.Field ?? "")).IsEquivalentTo([field]);
    }

    [Test]
    public async Task A_door_stated_as_a_number_is_no_form() =>
        await Assert.That(() => HouseStyleJson.Deserialize("""{"doorway":{"door":99}}""")).Throws<System.Text.Json.JsonException>();

    // ── a door's clear height ────────────────────────────────────────────────────────────────────────

    [Test]
    [Arguments(DoorHeadForm.None, DoorHeadFill.UpperSlab, 3, 3.0)]
    [Arguments(DoorHeadForm.Arched, DoorHeadFill.UpperSlab, 3, 2.5)]
    [Arguments(DoorHeadForm.Arched, DoorHeadFill.Solid, 3, 2.0)]
    public async Task A_head_takes_its_fill_off_the_clear_height(DoorHeadForm form, DoorHeadFill fill, int height, double clear) =>
        await Assert.That((double)new Doorway { Height = height, Head = new DoorHeadStyle { Form = form, Fill = fill } }.Clearance).IsEqualTo(clear);

    [Test]
    [Arguments(1, true)]
    [Arguments(2, false)]
    public async Task A_door_that_clears_less_than_two_blocks_is_a_complaint(int height, bool said)
    {
        var found = Said(new HouseStyle { Doorway = new Doorway { Height = height } }, HouseStyleRules.DoorClearance);

        await Assert.That(found.Select(finding => finding.Severity)).IsEquivalentTo(said ? [Severity.Complaint] : Array.Empty<Severity>());
    }

    // ── Block families ─────────────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task Cobblestone_is_neither_a_stair_nor_a_slab()
    {
        await Assert.That(Blocks.Is(Blocks.Cobblestone, BlockTag.Stair)).IsFalse();
        await Assert.That(Blocks.Is(Blocks.Cobblestone, BlockTag.Slab)).IsFalse();
    }

    [Test]
    public async Task Stone_brick_is_not_its_own_stair_id()
        // corvid-hollow's fault exactly: 98 is Stone Brick, 109 is Stone Brick Stairs.
        => await Assert.That(Blocks.Is(98, BlockTag.Stair)).IsFalse();

    [Test]
    [Arguments(44)]
    [Arguments(126)]
    [Arguments(182)]
    public async Task Single_slabs_are_slabs(int blockId)
        => await Assert.That(Blocks.Is(blockId, BlockTag.Slab)).IsTrue();

    [Test]
    [Arguments(43)]
    [Arguments(125)]
    [Arguments(181)]
    public async Task Double_slabs_are_not_slabs(int blockId)
    {
        await Assert.That(Blocks.Is(blockId, BlockTag.Slab)).IsFalse();
        await Assert.That(Blocks.Is(blockId, BlockTag.DoubleSlab)).IsTrue();
    }

    [Test]
    public async Task Logs_and_ground_are_named()
    {
        await Assert.That(Blocks.Is(Blocks.Log, BlockTag.Log)).IsTrue();
        await Assert.That(Blocks.Is(Blocks.Log2, BlockTag.Log)).IsTrue();
        await Assert.That(Blocks.Is(2, BlockTag.Soil)).IsTrue();     // Grass Block
        await Assert.That(Blocks.Is(3, BlockTag.Soil)).IsTrue();     // Dirt / Podzol
        await Assert.That(Blocks.Is(Blocks.Cobblestone, BlockTag.Soil)).IsFalse();
    }

    // ── a porch the wall it is attached to cannot carry (HS8) ─────────────────────────────────────────

    private static HouseStyle Porched(int wallCourses, int porchDepth, int doorHeight) => new()
    {
        Storeys = [new Storey { Clear = wallCourses }],
        Roof = new RoofStyle { Form = RoofForm.Gable, Pitch = 1, Overhang = 1 },
        Porch = new PorchStyle { Depth = porchDepth, Roof = RoofForm.Gable },
        Doorway = new Doorway { Width = 2, Height = doorHeight },
    };

    /// <summary>A three-course wall, a three-course door and a three-deep porch. The canopy is seated clear of
    /// the door and its ridge follows the form up, so it tops out above the eave of the house it is attached to
    /// and reads as a second building.</summary>
    [Test]
    public async Task A_canopy_that_climbs_past_its_own_wall_is_HS8()
    {
        var findings = HouseStyleValidation.Check(Porched(wallCourses: 3, porchDepth: 3, doorHeight: 3));

        var porch = findings.Single(finding => finding.Rule == HouseStyleRules.PorchHeadroom);
        await Assert.That(porch.Severity).IsEqualTo(Severity.Complaint);   // the porch is built either way
        await Assert.That(porch.Field).IsEqualTo("porch");
        await Assert.That(porch.Message).Contains("it ends -4 blocks over the porch roof");    // 3 + 2 + 2 wanted against 3
    }

    /// <summary>And a wall with the courses for it says nothing. The three numbers that buy them are all the
    /// author's, so each is proved to buy what the rule claims.</summary>
    [Test]
    [Arguments(7, 3, 3)]     // the wall raised to what the canopy wants
    [Arguments(6, 2, 3)]     // a shallower porch: one course of rise instead of two, so one course less wall
    [Arguments(5, 3, 1)]     // a lower door: two courses off the door is two courses off the wall
    public async Task A_wall_with_the_courses_its_porch_needs_says_nothing(int wall, int depth, int door)
    {
        var findings = HouseStyleValidation.Check(Porched(wall, depth, door));
        await Assert.That(findings.Any(finding => finding.Rule == HouseStyleRules.PorchHeadroom)).IsFalse();
    }

    /// <summary>A style with no porch is never asked.</summary>
    [Test]
    public async Task A_style_with_no_porch_is_not_HS8()
    {
        var findings = HouseStyleValidation.Check(Porched(3, 2, 3) with { Porch = null });
        await Assert.That(findings.Any(finding => finding.Rule == HouseStyleRules.PorchHeadroom)).IsFalse();
    }

    // ── a house on stilts ────────────────────────────────────────────────────────────────────────────

    private static HouseStyle OnStilts(int plate, DoorHeadForm head = DoorHeadForm.None, int open = 5) => new()
    {
        Foundation = new Foundation { Depth = plate },
        Doorway = new Doorway { Height = 3, Head = new DoorHeadStyle { Form = head } },
        Storeys = [new Storey { Clear = 5, Open = open > 0 ? new OpenCourses(1, open) : null }, new Storey { Clear = 4 }],
    };

    [Test]
    [Arguments(1, 5, true)]
    [Arguments(0, 5, false)]
    [Arguments(1, 2, false)]
    [Arguments(1, 0, false)]
    public async Task A_house_open_across_its_doorway_and_standing_on_a_plate_is_a_complaint(int plate, int open, bool said)
    {
        var found = Said(OnStilts(plate, open: open), HouseStyleRules.StiltFloor);

        await Assert.That(found.Select(finding => (finding.Severity, finding.Field))).IsEquivalentTo(said ? [(Severity.Complaint, "foundation.depth")] : Array.Empty<(Severity, string?)>());
    }

    [Test]
    [Arguments(DoorHeadForm.Arched, 5, true)]
    [Arguments(DoorHeadForm.None, 5, false)]
    [Arguments(DoorHeadForm.Arched, 0, false)]
    public async Task A_door_head_over_an_open_storey_is_a_complaint(DoorHeadForm head, int open, bool said) =>
        await Assert.That(Said(OnStilts(0, head, open), HouseStyleRules.DoorWithoutWall).Count).IsEqualTo(said ? 1 : 0);

    // ── beam ends, a footing and a shed ──────────────────────────────────────────────────────────────

    [Test]
    [Arguments(1, false, 2, true)]
    [Arguments(1, true, 2, false)]
    [Arguments(0, false, 2, false)]
    [Arguments(1, false, 1, false)]
    public async Task Beam_ends_ask_for_posts_on_every_storey_under_another(int beams, bool posts, int storeys, bool said)
    {
        var style = new HouseStyle { Beams = beams, Storeys = [.. Enumerable.Repeat(new Storey { Posts = posts }, storeys)] };

        await Assert.That(Said(style, HouseStyleRules.BeamsWithoutPosts).Select(finding => finding.Field)).IsEquivalentTo(said ? ["storeys[0].posts"] : Array.Empty<string?>());
    }

    [Test]
    [Arguments(1)]
    [Arguments(3)]
    public async Task A_footing_round_a_plate_of_any_depth_is_a_complaint(int depth)
    {
        var foundation = new Foundation { Depth = depth, Footing = true };

        await Assert.That(Said(new HouseStyle { Foundation = foundation }, HouseStyleRules.Footing).Single().Field).IsEqualTo("foundation.footing");
        await Assert.That(Said(new HouseStyle { Foundation = foundation with { Footing = false } }, HouseStyleRules.Footing)).IsEmpty();
    }

    [Test]
    public async Task A_shed_is_a_complaint_on_the_house_and_on_its_porch()
    {
        var porched = new HouseStyle { Porch = new PorchStyle { Depth = 2 } };

        await Assert.That(Said(porched, HouseStyleRules.ShedRoof)).IsEmpty();
        await Assert.That(Said(porched with { Roof = new RoofStyle { Form = RoofForm.Shed } }, HouseStyleRules.ShedRoof).Single().Field).IsEqualTo("roof.form");
        await Assert.That(Said(porched with { Porch = new PorchStyle { Depth = 2, Roof = RoofForm.Shed } }, HouseStyleRules.ShedRoof).Single().Field).IsEqualTo("porch.roof");
    }

    [Test]
    [Arguments(RoofForm.Gable)]
    [Arguments(RoofForm.Flat)]
    [Arguments(RoofForm.Hip)]
    [Arguments(RoofForm.Gambrel)]
    [Arguments(RoofForm.Saltbox)]
    public async Task Every_form_but_the_shed_is_a_roof_a_house_may_have(RoofForm form) =>
        await Assert.That(HouseStyleValidation.CheckRoofForm(form, "roof.form")).IsEmpty();
}
