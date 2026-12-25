using PgmStudio.Criteria;
using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>
/// A building placed as dressing rather than derived from a plan piece. What is worth asserting is the part
/// that differs from a room: the footprint is a dragged rectangle, so it has to survive being normalized and
/// turned; the placement is authored, so nothing may quietly refuse it; and it is cover, so every team has to
/// get the same building from the same side.
/// </summary>
public sealed class HousePropTests
{
    private static (VoxelWorld World, Dictionary<Column, int> SurfaceTop) Plateau(int size = 48)
    {
        var world = new VoxelWorld();
        var top = new Dictionary<Column, int>();
        for (var z = -size / 2; z < size / 2; z++)
            for (var x = -size / 2; x < size / 2; x++)
            {
                for (var y = 0; y < 7; y++) world.SetBlock(x, y, z, Blocks.Stone);
                world.SetBlock(x, 7, z, Blocks.Grass);
                top[(x, z)] = 8;
            }
        return (world, top);
    }

    private static DressingContext Context(
        Dictionary<Column, int> top, IReadOnlyList<PlacedProp> props,
        Func<int, int, KeepOut?>? keptClear = null, FoldMode symmetry = FoldMode.None)
        => new(top, props, keptClear ?? ((_, _) => null), new Fold(symmetry));

    private static HouseProp House(int minX, int minZ, int maxX, int maxZ, Side? front = null) => new()
    {
        Id = "h1",
        Wings = [new AuthoredWing([[minX, minZ], [maxX, maxZ]])],
        Front = front,
        Style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } },
    };

    /// <summary>A building of several touching wings, each as its own two opposite corners.</summary>
    private static HouseProp House(
        string id, Side? front, HouseStyle? style, params (int MinX, int MinZ, int MaxX, int MaxZ)[] wings)
        => new()
        {
            Id = id,
            Wings = [.. wings.Select(wing => new AuthoredWing(
                [[wing.MinX, wing.MinZ], [wing.MaxX, wing.MaxZ]]))],
            Front = front,
            Style = style ?? new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } },
        };

    private static HouseProp House(
        string id, Side? front, params (int MinX, int MinZ, int MaxX, int MaxZ)[] wings)
        => House(id, front, style: null, wings);

    /// <summary>How tall a column stands over the ground, or 0 where nothing was built.</summary>
    private static int Height(VoxelWorld world, int x, int z)
    {
        var top = 0;
        for (var y = 8; y < 40; y++) if (world.GetBlock(x, y, z).Id != Blocks.Air) top = y;
        return top;
    }

    // ── the footprint ──────────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_rectangle_reads_the_same_whichever_corner_was_dragged_from()
    {
        // Two corners, four ways round: an author dragging up-left and one dragging down-right placed the
        // same building, and a stamp that took the points in order would build one of them backwards.
        var forward = House(4, 6, 12, 14).Plan();
        await Assert.That(forward).IsNotNull();
        await Assert.That(forward!.Bounds).IsEqualTo(ColumnRect.FromSize(4, 6, 9, 9));
        await Assert.That(House(12, 14, 4, 6).Plan()!.Bounds).IsEqualTo(forward.Bounds);
        await Assert.That(House(12, 6, 4, 14).Plan()!.Bounds).IsEqualTo(forward.Bounds);
    }

    [Test]
    [Arguments(2, 8, true)]          // two walls and no inside
    [Arguments(3, 8, false)]
    [Arguments(4, 4, false)]
    public async Task A_wing_under_5_blocks_across_is_a_complaint_and_one_with_no_inside_a_refusal(int across, int along, bool refuses)
    {
        var house = House(0, 0, across - 1, along - 1);

        await Assert.That(house.Plan() is null).IsEqualTo(refuses);
        await Assert.That(house.Check().Select(finding => (finding.Key, finding.Refuses))).IsEquivalentTo([(refuses ? HousePropRules.WingWithoutInside : HousePropRules.WingShape, refuses)]);
    }

    [Test]
    public async Task A_wing_of_5_blocks_across_raises_nothing_and_a_house_of_no_corners_is_no_plan()
    {
        await Assert.That(House(0, 0, 4, 4).Check()).IsEmpty();
        await Assert.That(new HouseProp { Wings = [new AuthoredWing([[0, 0]])] }.Plan()).IsNull();
        await Assert.That(new HouseProp { Wings = [] }.Plan()).IsNull();
    }

    [Test]
    [Arguments("""{"corner1":[0,0],"corner2":[8,8]}""")]
    [Arguments("""{"corners":null}""")]
    [Arguments("""{"corners":[null,[8,8]]}""")]
    [Arguments("null")]
    public async Task A_wing_that_states_no_corners_is_refused(string wing)
    {
        var house = (HouseProp)DressingJson.Deserialize($$"""{"props":[{"kind":"house","id":"hall","seed":1,"wings":[{{wing}}]}]}""").Props.Single();

        await Assert.That(house.Check().Single(finding => finding.Refuses).Key).IsEqualTo(HousePropRules.WingWithoutInside);
        await Assert.That(house.Plan()).IsNull();
    }

    [Test]
    public async Task Wings_stated_as_null_are_no_wings()
    {
        var house = (HouseProp)DressingJson.Deserialize("""{"props":[{"kind":"house","id":"hall","seed":1,"wings":null}]}""").Props.Single();

        await Assert.That(house.Check().Single().Key).IsEqualTo(HousePropRules.NoWings);
    }

    [Test]
    public async Task The_least_span_covers_the_pad_a_room_is_built_around()
    {
        // The one number serves two readings — two walls and an inside for a wing, a pad and the clear floor
        // it keeps for a room — and it is only one number while it is enough for both.
#pragma warning disable TUnitAssertions0005 // the constant is the subject: this pins a number the author stated
        await Assert.That(RoomFrames.LeastSpan)
            .IsGreaterThanOrEqualTo(RoomFrames.PadSpan + 2 * RoomFrames.PadWallClearance);
#pragma warning restore TUnitAssertions0005
    }

    [Test]
    public async Task A_second_wing_too_small_to_hold_two_walls_and_an_inside_is_no_footprint_either()
    {
        // The rule is per wing, not just over the plan as a whole: a sliver a room can never compose out of is
        // no more a wing than it is a building on its own. Both wings abut the hall's whole north edge, so the
        // only thing separating the two cases is the sliver's own width.
        await Assert.That(House("h", null, (0, 0, 8, 8), (2, 9, 3, 16)).Plan()).IsNull();
        await Assert.That(House("h", null, (0, 0, 8, 8), (2, 9, 6, 16)).Plan()).IsNotNull();
    }

    /// <summary>A joint that is no junction is a complaint with its rule, and the building is raised.</summary>
    [Test]
    [Arguments("overlapping", 6, 5, 10, 12, "HJ1")]
    [Arguments("half on", 6, 7, 14, 12, "HJ2")]
    [Arguments("side by side, ridges parallel", 0, 7, 10, 11, "HJ3")]
    public async Task A_joint_that_is_no_junction_is_a_complaint_and_the_house_stands(
        string shape, int minX, int minZ, int maxX, int maxZ, string rule)
    {
        var prop = House("h", null, (0, 0, 10, 6), (minX, minZ, maxX, maxZ));
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top, [prop]));

        await Assert.That((shape, prop.Plan() is null)).IsEqualTo((shape, false));
        await Assert.That(prop.Check().Select(finding => (finding.Key, finding.Refuses))).IsEquivalentTo([(rule, false)]);
        await Assert.That((shape, tally.Houses)).IsEqualTo((shape, 1));
        await Assert.That(tally.Declines.Where(finding => finding.Rule == rule).Select(finding => finding.Severity))
            .IsEquivalentTo([(Severity?)Severity.Complaint]);
    }

    [Test]
    public async Task Every_complaint_of_a_house_is_raised_together()
    {
        var prop = House("h", null, (0, 0, 19, 14), (0, 15, 19, 18));

        await Assert.That(prop.Check().Select(finding => finding.Key).Distinct())
            .IsEquivalentTo([HousePropRules.WingShape, HousePropRules.PastCap, WingJointRules.SideBySide]);
    }

    /// <summary>A plan that <em>is</em> a building says so by having nothing to say — the same L every other
    /// test here builds on, and the one shape the three above are each a spoiled copy of.</summary>
    [Test]
    public async Task A_plan_whose_wings_make_a_building_carries_no_fault()
    {
        await Assert.That(House("h", null, (0, 0, 10, 6), (0, 7, 5, 13)).Check()).IsEmpty();
        await Assert.That(House(0, 0, 8, 8).Check()).IsEmpty();
    }

    [Test]
    public async Task A_house_past_the_cap_is_a_complaint()
    {
        // The prop is for small houses, so it carries a ceiling as well as a floor: three times the 8x8 shell a
        // wool cage is stamped in, because scenery covering much more than a few of those competes with the
        // objectives for the ground. Area rather than a side length, so a long low building is as buildable as
        // a square one — height is the roof's business and is bounded over the shorter side.
        await Assert.That(House(0, 0, 11, 15).Check()).IsEmpty();   // 12x16 = 192, the largest there is
        await Assert.That(House(0, 0, 15, 11).Check()).IsEmpty();   // the same rectangle turned
        await Assert.That(House(0, 0, 13, 12).Check()).IsEmpty();   // 14x13 = 182, a different shape of it
        await Assert.That(House(0, 0, 11, 16).Check().Single().Severity).IsEqualTo(Severity.Complaint); // 12x17 = 204
        await Assert.That(House(0, 0, 19, 29).Check().Single().Severity).IsEqualTo(Severity.Complaint); // 20x30 = 600, a building, not scenery
    }

    [Test]
    public async Task The_cap_is_the_ground_the_wings_actually_cover_not_the_box_drawn_round_them()
    {
        // A long, shallow wing off the end of a deeper one spans a box far past the cap — the box is 25x12 =
        // 300 — but the two wings themselves cover far less of it: the notch between them is ground the
        // building never stands on, and a building of several wings is held to the same number as one, over
        // the ground it actually claims rather than the rectangle drawn round the whole plan.
        var oversizedBox = House("h", null, (0, 0, 5, 11), (6, 0, 24, 3));
        var plan = oversizedBox.Plan();
        await Assert.That(plan).IsNotNull();
        await Assert.That(plan!.Cells.Count).IsLessThanOrEqualTo(SizeCriteria.LargestHouse);
        await Assert.That(plan.Cells.Count).IsLessThan((24 - 0 + 1) * (11 - 0 + 1));
    }

    [Test]
    public async Task A_building_past_the_cap_is_raised_whole()
    {
        var (world, top) = Plateau(size: 96);
        var tally = Decorator.Decorate(world, Context(top, [House(-20, -20, 10, 20)]));   // 31x41
        await Assert.That(tally.Houses).IsEqualTo(1);
        await Assert.That(tally.Declines.Select(finding => (finding.Key, finding.Refuses))).IsEquivalentTo([(HousePropRules.PastCap, false)]);
        await Assert.That(Height(world, -20, 0)).IsGreaterThan(8);
    }

    [Test]
    public async Task The_cap_is_the_props_own_and_never_the_stampers()
    {
        // A wool cage and a spawn cube go through the same stamper, and their footprints come from the plan
        // piece they sit on (WX1) — a map's own geometry, which a dressing limit has no business refusing.
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 40, 40)), 64, new HouseStyle());    // 1600 blocks, far past the prop cap
        await Assert.That(world.GetBlock(0, 65, 0).Id).IsNotEqualTo(Blocks.Air);
    }

    // ── the placement ──────────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_building_stands_on_the_rectangle_that_was_dragged_and_nowhere_else()
    {
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top, [House(2, 3, 10, 9)]));

        await Assert.That(tally.Houses).IsEqualTo(1);
        await Assert.That(Height(world, 2, 3)).IsGreaterThan(8);       // a corner of the rectangle
        await Assert.That(Height(world, 10, 9)).IsGreaterThan(8);      // the opposite one
        await Assert.That(Height(world, 12, 9)).IsEqualTo(0);          // two blocks past it, untouched
    }

    // ── a building of more than one wing ───────────────────────────────────────────────────────
    [Test]
    public async Task Two_touching_wings_of_one_prop_stand_as_one_house_rather_than_colliding()
    {
        // The overlap rule's other half: two authored rectangles that overlap are two buildings colliding
        // (MG7), but a wing that shares its edge cells with its own prop's other wing is not a second building
        // — it never reaches the taken set at all, since the whole plan is composed and checked once.
        var (world, top) = Plateau();
        var ell = House("h", null, (0, 0, 10, 6), (0, 7, 5, 13));
        var tally = Decorator.Decorate(world, Context(top, [ell]));

        await Assert.That(tally.Houses).IsEqualTo(1);
        await Assert.That(Height(world, 5, 3)).IsGreaterThan(8);     // inside the hall
        await Assert.That(Height(world, 3, 10)).IsGreaterThan(8);    // inside the cross wing
        await Assert.That(Height(world, 3, 6)).IsGreaterThan(8);     // the crook where the two wings meet
    }

    [Test]
    public async Task A_house_of_two_wings_placed_through_the_decorator_is_sealed_and_stands_on_six_posts()
    {
        // The stamp itself is proven closed and six-posted by HouseStamperTests; this is the round trip through
        // the authoring shape and the symmetry turn, so a regression in how the Decorator composes and turns
        // the plan is caught here rather than only at the stamper's own, narrower door.
        var (world, top) = Plateau();
        var glazed = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.StainedGlass } };
        var ell = House("h", null, glazed, (0, 0, 10, 6), (0, 7, 5, 13));
        Decorator.Decorate(world, Context(top, [ell]));

        var floorY = 7;   // Plateau's flat surface top (8) minus one — Ground seats the floor a course under it
        var posts = 0;
        for (var x = -1; x <= 11; x++)
            for (var z = -1; z <= 13; z++)
                if (world.GetBlock(x, floorY + 3, z).Id == Blocks.Log) posts++;
        await Assert.That(posts).IsEqualTo(6);

        // Started deep in the crook, the cell furthest from either wing's own straight run of wall.
        var start = (3, floorY + 1, 4);
        var seen = new HashSet<BlockPlace> { start };
        var queue = new Queue<BlockPlace>([start]);
        var escaped = false;
        while (queue.Count > 0 && !escaped)
        {
            var (x, y, z) = queue.Dequeue();
            if (x < -6 || x > 16 || z < -6 || z > 18 || y > 40) { escaped = true; break; }
            foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
            {
                var next = (x + dx, y + dy, z + dz);
                if (world.GetBlock(next.Item1, next.Item2, next.Item3).Id != Blocks.Air) continue;
                if (seen.Add(next)) queue.Enqueue(next);
            }
        }
        await Assert.That(escaped).IsFalse();
    }

    [Test]
    public async Task A_building_stands_through_the_keep_out_mask_but_never_through_a_doors_approach()
    {
        // A room's own margin is not a reason to lose a building someone drew: the mask keeps the small props
        // off the cells the map is played through, and a rectangle drawn on the canvas is not one of those.
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top, [House(2, 3, 10, 9)], keptClear: (_, _) => KeepOut.Spawn));

        await Assert.That(tally.Houses).IsEqualTo(1);
        await Assert.That(Height(world, 2, 3)).IsGreaterThan(8);

        // The lane in front of a door is the exception, and the one piece of played-through ground a building
        // is big enough to close entirely. Declined and named, rather than refusing the whole export.
        var (lane, laneTop) = Plateau();
        var approach = new Dictionary<string, Columns> { [PlayRegions.DoorApproach] = Columns.Of([ColumnRect.FromSize(0, 3, 40, 20)]) };
        var blocked = Decorator.Decorate(lane, Context(laneTop, [House(2, 3, 10, 9)], keptClear: (_, _) => KeepOut.Spawn) with { Regions = approach });

        await Assert.That(blocked.Houses).IsEqualTo(0);
        var decline = blocked.Declines.Single();
        await Assert.That(decline.Rule).IsEqualTo(DressingRules.KeptClear);
        await Assert.That(decline.Message).Contains("prop off door approach fails house:h1");
        await Assert.That(decline.SubjectIds).IsEquivalentTo(new[] { "h1" });
    }

    [Test]
    public async Task A_building_claims_its_own_ground_so_nothing_grows_through_the_walls()
    {
        // The other half of the mask question, and the half that does apply: a building's cells join the pass's
        // running claim exactly as a path's do, so the cover placed after it stops at the walls.
        var (world, top) = Plateau();
        var flora = new FloraProp
        {
            Id = "f1", Outline = new() { Type = OutlineKinds.Polygon, Vertices = [[-20, -20], [20, -20], [20, 20], [-20, 20]] },
            Spec = new FloraSpec(Coverage: 1.0, FlowerShare: 0, TallShare: 0),
        };
        Decorator.Decorate(world, Context(top, [House(2, 3, 10, 9), flora]));

        // The course a plant would stand in, inside the building's footprint, holds the building and not a fern.
        for (var x = 3; x <= 9; x++)
            for (var z = 4; z <= 8; z++)
                await Assert.That(Blocks.Is(world.GetBlock(x, 8, z).Id, BlockTag.Growing)).IsFalse();
    }

    [Test]
    public async Task A_building_with_no_ground_under_it_raises_nothing()
    {
        // Not policy — physics. A footprint over the void has nothing to stand on, and a floor cannot be
        // seated at a course that does not exist.
        var world = new VoxelWorld();
        var tally = Decorator.Decorate(world, Context([], [House(2, 3, 10, 9)]));
        await Assert.That(tally.Houses).IsEqualTo(0);
    }

    [Test]
    public async Task A_building_settles_into_a_slope_rather_than_standing_over_its_low_side()
    {
        // Seated on the *lowest* column it covers, the rule every prop follows: the alternative leaves the
        // downhill wall hanging in the air on stilts.
        var (world, top) = Plateau();
        for (var x = 6; x <= 10; x++)
            for (var z = 3; z <= 9; z++)
            {
                world.SetBlock(x, 8, z, Blocks.Stone);
                world.SetBlock(x, 9, z, Blocks.Grass);
                top[(x, z)] = 10;                       // that half of the footprint stands two blocks higher
            }

        Decorator.Decorate(world, Context(top, [House(2, 3, 10, 9)]));
        // The floor is one course under the low ground, so the building sinks into the high side instead.
        await Assert.That(world.GetBlock(2, 7, 3).Id).IsNotEqualTo(Blocks.Air);
    }

    // ── the fan ────────────────────────────────────────────────────────────────────────────────────
    [Test]
    public async Task A_building_is_raised_at_every_image_of_its_orbit()
    {
        var (world, top) = Plateau();
        var tally = Decorator.Decorate(world, Context(top, [House(4, 4, 12, 10)], symmetry: FoldMode.Rot180));

        await Assert.That(tally.Houses).IsEqualTo(2);
        await Assert.That(Height(world, 6, 6)).IsGreaterThan(8);
        await Assert.That(Height(world, -6, -6)).IsGreaterThan(8);     // the other team's, about the origin
    }

    [Test]
    public async Task A_quarter_turn_swaps_a_buildings_width_and_depth()
    {
        // The whole reason the footprint is stored as two corners: a rectangle turned ninety degrees is a
        // rectangle whose width and depth have swapped, and taking the corners round the orbit says that
        // without the stamp having to be told it happened.
        var symmetry = new Fold(FoldMode.Rot90);
        var turned = new HouseProp
        {
            Wings = [new AuthoredWing(symmetry.ImageRing(House(2, 2, 12, 6).Wings[0].Corners, 1))],
        }.Plan();

        await Assert.That(turned).IsNotNull();
        await Assert.That(turned!.Bounds.Width).IsEqualTo(5);           // was the depth
        await Assert.That(turned.Bounds.Depth).IsEqualTo(11);           // was the width
    }

    /// <summary>
    /// <b>A wing's own statements turn with it, and its ridge turns too.</b> Every image of a building is the
    /// same building, so a wing that projects still projects and a wing roofed as a hip is still hipped — those
    /// are what the building is, not where it stands. The ridge is the one of them a quarter turn <em>changes</em>:
    /// stated along x it comes out along z, and dropped instead it re-reads from the turned proportions — which
    /// on a square wing ties, turning a T into two ranges side by side and losing the junction entirely.
    /// </summary>
    [Test]
    public async Task A_turned_wing_keeps_what_it_states_and_turns_its_ridge_with_it()
    {
        var symmetry = new Fold(FoldMode.Rot90);
        var plan = new BuildingPlan([
            new Wing(ColumnRect.FromLast(0, 6, 9, 10)),
            new Wing(ColumnRect.FromLast(0, 0, 4, 4), new WingSpec(StoreysHigh: 2, Form: RoofForm.Hip, Ridge: RidgeAxis.AlongZ, Projects: true)),
        ]);

        var turned = plan.CarriedBy(symmetry.Copies[0]).Wings[1];

        await Assert.That(turned.Ridge).IsEqualTo(RidgeAxis.AlongX);
        await Assert.That((turned.Spec.StoreysHigh, turned.Spec.Form, turned.Spec.Projects))
            .IsEqualTo((2, (RoofForm?)RoofForm.Hip, true));

        // Turned four times it is back where it started, ridge included — a quarter turn that only sometimes
        // swapped the axis would not close the orbit.
        var round = plan;
        for (var k = 0; k < 4; k++) round = round.CarriedBy(symmetry.Copies[0]);
        await Assert.That(round.Wings[1].Ridge).IsEqualTo(RidgeAxis.AlongZ);

        // A wing that left its ridge to its proportions has none to carry, and re-reads it from the turn.
        var loose = new BuildingPlan([new Wing(ColumnRect.FromLast(0, 0, 9, 4))]).CarriedBy(symmetry.Copies[0]).Wings[0];
        await Assert.That(loose.Ridge).IsNull();
        await Assert.That(loose.RidgeAlongX).IsFalse();          // ten deep and five wide once turned
    }

    /// <summary>
    /// A wing is a rectangle of <b>cells</b>, so its half-turn image is the rectangle on the far side of the
    /// boundary the board turns about — its low edge pairing with the image's high edge at <c>-1</c>. Turning
    /// its corners as if they were positions lands the image one block short, which is a building standing a
    /// block from its own mirror on ground that mirrors exactly.
    /// </summary>
    [Test]
    public async Task A_turned_wing_and_its_image_straddle_the_boundary_the_board_turns_about()
    {
        var symmetry = new Fold(FoldMode.Rot180);
        var wing = new Wing(ColumnRect.FromLast(25, 66, 34, 78));

        var image = new BuildingPlan([wing]).CarriedBy(symmetry.Copies[0]).Wings[0];

        await Assert.That(wing.Rect.MinX + image.Rect.LastX).IsEqualTo(-1);
        await Assert.That(wing.Rect.LastX + image.Rect.MinX).IsEqualTo(-1);
        await Assert.That(wing.Rect.MinZ + image.Rect.LastZ).IsEqualTo(-1);
        await Assert.That(wing.Rect.LastZ + image.Rect.MinZ).IsEqualTo(-1);

        // And it covers the same ground it did, which is what a re-floored corner quietly costs.
        await Assert.That(image.Rect.LastX - image.Rect.MinX).IsEqualTo(wing.Rect.LastX - wing.Rect.MinX);
        await Assert.That(image.Rect.LastZ - image.Rect.MinZ).IsEqualTo(wing.Rect.LastZ - wing.Rect.MinZ);
    }

    [Test]
    [Arguments(FoldMode.MirrorX, Side.West, Side.East)]
    [Arguments(FoldMode.MirrorZ, Side.North, Side.South)]
    [Arguments(FoldMode.Rot180, Side.North, Side.South)]
    [Arguments(FoldMode.Rot90, Side.North, Side.East)]
    public async Task A_doorway_turns_with_the_building_it_is_cut_in(FoldMode mode, Side front, Side image)
    {
        // Fanning the rectangle alone puts a copy on the far side of the map with its door still on the same
        // compass side — so a mirrored pair face the same way and one team walks out toward the other's half.
        var symmetry = new Fold(mode);
        await Assert.That(front.Turned(symmetry.ImageTurn(1))).IsEqualTo(image);
        await Assert.That(front.Turned(symmetry.ImageTurn(0))).IsEqualTo(front);

        // And the turn composes: the k-th image's wall is the first image's turned k-1 times more, which is
        // what makes a quarter turn a quarter turn rather than a lookup table that happens to agree twice.
        var walked = front;
        for (var k = 1; k < symmetry.Order; k++)
        {
            walked = walked.Turned(symmetry.ImageTurn(1));
            await Assert.That(front.Turned(symmetry.ImageTurn(k))).IsEqualTo(walked);
        }
    }

    [Test]
    public async Task A_chosen_wall_is_the_wall_the_doorway_is_actually_cut_in()
    {
        var (world, top) = Plateau();
        Decorator.Decorate(world, Context(top, [House(2, 3, 12, 11, Side.East)]));

        // An open door on the +x wall, and none on the −x wall opposite it.
        var openOnPosX = 0;
        var openOnNegX = 0;
        for (var z = 4; z <= 10; z++)
            for (var y = 9; y <= 11; y++)
            {
                if (world.GetBlock(12, y, z).Id == Blocks.Air) openOnPosX++;
                if (world.GetBlock(2, y, z).Id == Blocks.Air) openOnNegX++;
            }

        await Assert.That(openOnPosX).IsGreaterThan(0);
        await Assert.That(openOnNegX).IsEqualTo(0);
    }

    // ── what the pass claims: the claim is the placement's, not the document's ─────────────────
    [Test]
    public async Task A_building_that_was_raised_claims_its_whole_footprint()
    {
        var (world, top) = Plateau();
        var placed = Decorator.Decorate(world, Context(top, [House(0, 0, 4, 4)]));

        var cells = placed.Structures.SelectMany(claim => claim.Cells).ToList();
        await Assert.That(cells).Contains((0, 0));
        await Assert.That(cells).Contains((2, 1));            // interior of the 5x5 footprint
        await Assert.That(cells.Count).IsGreaterThanOrEqualTo(6);
    }

    [Test]
    public async Task A_building_claims_its_stamped_extent_and_not_its_wall_rectangle()
    {
        // The eaves ring is as much the building as the walls are: a roof's overhang and verge lay past the
        // wall by design, and a column the stamper never claimed reads by material alone — which is the eaves
        // reading as foliage where a style's verge is a log.
        var (world, top) = Plateau(size: 96);
        var overhung = new HouseStyle
        {
            Roof = new RoofStyle { Overhang = 2 },
            Doorway = new Doorway { Door = DoorMaterial.Air },
        };
        var placed = Decorator.Decorate(
            world, Context(top, [House("h1", null, overhung, (20, 20, 24, 24))]));

        var cells = placed.Structures.SelectMany(claim => claim.Cells).ToHashSet();
        await Assert.That(cells).Contains((20, 20));          // inside the wall rectangle
        await Assert.That(cells).Contains((23, 22));
        await Assert.That(cells).Contains((18, 18));          // the eaves corner, two out on both axes
        await Assert.That(cells).Contains((26, 26));          // the far corner
        await Assert.That(cells).DoesNotContain((17, 21));    // and it stops where the overhang says it does
    }

    [Test]
    public async Task Each_orbit_image_of_a_building_carries_its_own_owner()
    {
        // Two images of one authored house are two buildings standing in two places, not one claim repeated —
        // the record tells them apart by this owner alone.
        var (world, top) = Plateau(size: 96);
        var placed = Decorator.Decorate(
            world, Context(top, [House(10, 10, 14, 14)], symmetry: FoldMode.Rot180));

        await Assert.That(placed.Houses).IsEqualTo(2);
        // Two claims that are one identity seen twice: same unit, different image — which is what lets a
        // reader pair a building with its own mirror instead of matching cell sets and hoping.
        var owners = placed.Structures.Select(claim => claim.Piece).ToList();
        await Assert.That(owners.Select(owner => owner.Identity).Distinct().Count()).IsEqualTo(1);
        await Assert.That(owners.Select(owner => owner.Image).Order()).IsEquivalentTo(new[] { 0, 1 });
        await Assert.That(owners).Contains(new PieceId("house", "h1", 0));
        await Assert.That(owners).Contains(new PieceId("house", "h1", 1));

        var cells = placed.Structures.SelectMany(claim => claim.Cells).ToList();
        await Assert.That(cells).Contains((10, 10));
        await Assert.That(cells).Contains((-10, -10));        // the rot_180 image
    }

    [Test]
    public async Task Two_different_buildings_never_share_an_owner()
    {
        var (world, top) = Plateau(size: 96);
        var placed = Decorator.Decorate(world, Context(top,
            [House("h1", null, (0, 0, 3, 2)), House("h2", null, (40, 40, 43, 42))]));

        await Assert.That(placed.Structures.Select(claim => claim.Piece).Distinct().Count())
            .IsEqualTo(placed.Structures.Count());
    }

    [Test]
    public async Task Trees_and_boulders_claim_nothing()
    {
        // Their material already reads unambiguously (a log, a leaf, plain stone) — provenance exists for the
        // Ground/Structure pair a material test gets wrong, which neither of these is.
        var (world, top) = Plateau();
        var placed = Decorator.Decorate(world, Context(top,
            [new TreeProp { Id = "t1", X = 5, Z = 5, Seed = 1 },
             new BoulderProp { Id = "b1", X = 18, Z = 18, Seed = 1 }]));

        await Assert.That(placed.Structures).IsEmpty();
    }

    [Test]
    public async Task A_building_the_pass_declined_to_place_claims_nothing()
    {
        // The defect, as a test. Two authored houses whose stamped rings overlap: the first stands,
        // the second is dropped whole by MG7, and a claim rebuilt from the author's intent would have claimed
        // both — 56 columns of Structure over bare ground on the measured board, with a stage image drawing a
        // building that is not there and saying it was certain.
        var (world, top) = Plateau();
        var placed = Decorator.Decorate(world, Context(top,
            [House("a", null, (0, 0, 8, 8)), House("b", null, (6, 6, 14, 14))]));

        await Assert.That(placed.Houses).IsEqualTo(1);
        await Assert.That(placed.Structures.Count).IsEqualTo(1);
        await Assert.That(placed.Structures.Single().Piece).IsEqualTo(new PieceId("house", "a", 0));
    }

    [Test]
    public async Task A_building_over_void_claims_nothing()
    {
        // The other drop: no ground under the plan at all. Same rule, arrived at differently — a claim taken
        // from the placement cannot outlive either refusal, which is the whole reason it is taken from there.
        var (world, top) = Plateau();
        var placed = Decorator.Decorate(world, Context(top, [House(100, 100, 108, 108)]));

        await Assert.That(placed.Houses).IsEqualTo(0);
        await Assert.That(placed.Structures).IsEmpty();
    }
}
