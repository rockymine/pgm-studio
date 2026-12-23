using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Painting;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Tests;

/// <summary>
/// Storeys stacked inside a building. A storey is measured by the air a
/// player stands in, so the assertions are about that air and about what closes it: every storey has its three
/// blocks of clear, every slab but the top one is there, and every slab has a ladder standing through it. A
/// stack of sealed volumes is the failure this guards — a building with rooms nobody can reach.
/// </summary>
public sealed class HouseStoreyTests
{
    private const int FloorY = 64;

    private static HouseStyle Stacked(int count, int clear = 3, RoofForm form = RoofForm.Flat) => new()
    {
        Roof = new RoofStyle { Form = form, Hole = false },
        Storeys = [.. Enumerable.Range(0, count).Select(_ => new Storey { Clear = clear })],
    };

    private static VoxelWorld House(int width, int depth, HouseStyle style)
    {
        var world = new VoxelWorld();
        HouseStamper.Stamp(world, new BuildingPlan(ColumnRect.FromSize(0, 0, width, depth)), FloorY, style,
            doors: [new RoomDoor(Side.North, width / 2, 1)]);
        return world;
    }

    // ── the arithmetic ─────────────────────────────────────────────────────────────────────────────
    /// <summary>A storey spends its headroom, plus one course on the slab over it when something stands there.
    /// Three storeys of three clear is 3+1 + 3+1 + 3 = 11 courses, not 9 and not 12.</summary>
    [Test]
    [Arguments(1, 3, 3)]
    [Arguments(2, 3, 7)]
    [Arguments(3, 3, 11)]
    [Arguments(2, 5, 11)]
    [Arguments(3, 4, 14)]
    public async Task A_storey_spends_its_headroom_plus_the_slab_over_it(int count, int clear, int courses)
        => await Assert.That(Stacked(count, clear).WallCourses).IsEqualTo(courses);

    /// <summary>A room has to be stood up in, so a clear under three is read as three however it was asked
    /// for. The wall height of a plain shell is <em>not</em> a clear and is taken as stated — a style saved
    /// before storeys existed is the building it always was.</summary>
    [Test]
    public async Task A_room_is_never_shorter_than_three_but_a_plain_wall_is_taken_as_stated()
    {
        await Assert.That(Stacked(1, clear: 1).WallCourses).IsEqualTo(3);
        await Assert.That(Stacked(2, clear: 2).WallCourses).IsEqualTo(7);

        var shed = new HouseStyle { Wall = RoomPart.Of(new SolidMaterial(Blocks.Planks), 2) };
        await Assert.That(shed.Storeys).IsEmpty();
        await Assert.That(shed.WallCourses).IsEqualTo(2);
    }

    /// <summary>Each storey's floor sits on the slab of the one below, so the bases are the running sum of the
    /// courses spent under them.</summary>
    [Test]
    public async Task Each_storey_stands_on_the_slab_below_it()
        => await Assert.That(Stacked(3, clear: 4).StoreyFloors).IsEquivalentTo([0, 5, 10]);

    // ── the stamped building ───────────────────────────────────────────────────────────────────────
    /// <summary>The slab is where the arithmetic says it is: solid across the interior at the top of each
    /// storey but the last, and air through the whole of the clear under it.</summary>
    [Test]
    public async Task A_slab_closes_every_storey_but_the_top_one()
    {
        var world = House(9, 9, Stacked(3));
        var (x, z) = (4, 6);                        // interior, clear of the ladder in the door wall's corner

        foreach (var slab in (int[])[FloorY + 4, FloorY + 8])
        {
            await Assert.That(world.GetBlock(x, slab, z).Id).IsNotEqualTo(Blocks.Air);
            for (var clear = 1; clear <= 3; clear++)
                await Assert.That(world.GetBlock(x, slab - clear, z).Id).IsEqualTo(Blocks.Air);
        }

        // The top storey's lid is the roof, not a slab: its three blocks of clear run to the eave.
        for (var clear = 1; clear <= 3; clear++)
            await Assert.That(world.GetBlock(x, FloorY + 8 + clear, z).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>Every storey can be stood up in — three blocks of air over its own floor, on every storey,
    /// measured through the middle of the room.</summary>
    [Test]
    [Arguments(2)]
    [Arguments(3)]
    [Arguments(5)]
    public async Task Every_storey_has_its_clear(int count)
    {
        var style = Stacked(count, clear: 4);
        var world = House(11, 11, style);
        var bases = style.StoreyFloors;

        for (var level = 0; level < count; level++)
            for (var clear = 1; clear <= 4; clear++)
                await Assert.That(world.GetBlock(5, FloorY + bases[level] + clear, 7).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>A ladder stands through every slab, hung on the door wall one cell in from an interior corner
    /// — the cells the chests and the wool monuments do not take — and facing away from the wall behind it.
    /// It reaches the slab so a player steps off onto the floor rather than into its underside.</summary>
    [Test]
    public async Task A_ladder_climbs_through_every_slab()
    {
        var world = House(9, 9, Stacked(3));
        var (x, z) = (2, 1);                        // one along the −z wall from its corner, one cell inside

        foreach (var slab in (int[])[FloorY + 4, FloorY + 8])
            for (var y = slab - 3; y <= slab; y++)
            {
                var block = world.GetBlock(x, y, z);
                await Assert.That(block.Id).IsEqualTo(Blocks.Ladder);
                await Assert.That(block.Data).IsEqualTo(3);         // hung on −z, facing +z
            }
    }

    /// <summary>The ladder moves to the far end of the door wall when the doorway would stand in it — a ladder
    /// in the doorway is a ladder in the way.</summary>
    [Test]
    public async Task A_wide_doorway_pushes_the_ladder_to_the_other_end()
    {
        var world = new VoxelWorld();
        HouseStamper.Stamp(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 9, 9)), FloorY, Stacked(2),
            doors: [new RoomDoor(Side.North, 1, 4)]);

        await Assert.That(world.GetBlock(2, FloorY + 2, 1).Id).IsNotEqualTo(Blocks.Ladder);
        await Assert.That(world.GetBlock(6, FloorY + 2, 1).Id).IsEqualTo(Blocks.Ladder);
    }

    /// <summary>Windows are seated in each storey's own frame, so a sill of two is two blocks over
    /// <em>this</em> floor: the same openings at the same plan positions, one band per storey.</summary>
    [Test]
    public async Task Windows_repeat_in_every_storeys_own_frame()
    {
        var style = Stacked(3, clear: 5) with { Windows = WindowStyle.Glazed with { Sill = 2, Height = 2 } };
        var world = House(13, 11, style);
        var bases = style.StoreyFloors;

        // Every glass cell of the far wall, as an offset within its own storey. Offsets rather than heights is
        // the whole assertion: the same window in the same place, one storey up.
        var bands = bases
            .Select(at => (
                from x in Enumerable.Range(0, 13)
                from course in Enumerable.Range(1, 4)
                where world.GetBlock(x, FloorY + at + course, 10).Id == Blocks.GlassPane
                select (x, course)).ToList())
            .ToList();

        await Assert.That(bands[0]).IsNotEmpty();
        foreach (var band in bands.Skip(1)) await Assert.That(band).IsEquivalentTo(bands[0]);
    }

    /// <summary>A stack of storeys is still one closed shell: the slabs and the ladder holes cut through the
    /// inside of the building, never through its skin.
    ///
    /// <para>Every storey is seeded, not just the ground one. To a flood fill a ladder is a solid block, so a
    /// stack is a column of separate volumes here even though a player climbs freely between them — walking
    /// air out of the ground floor would say nothing about the two rooms above it.</para></summary>
    [Test]
    [Arguments(RoofForm.Flat)]
    [Arguments(RoofForm.Gable)]
    [Arguments(RoofForm.Hip)]
    public async Task A_stacked_house_is_still_sealed(RoofForm form)
    {
        var style = Stacked(3, form: form) with { Doorway = new Doorway { Door = DoorMaterial.StainedGlass } };
        var world = House(11, 9, style);

        var seeds = style.StoreyFloors.Select(at => (5, FloorY + at + 1, 4)).ToList();
        var seen = new HashSet<(int X, int Y, int Z)>(seeds);
        var queue = new Queue<(int X, int Y, int Z)>(seeds);
        while (queue.Count > 0)
        {
            var (x, y, z) = queue.Dequeue();
            if (x < -6 || x > 17 || z < -6 || z > 15 || y > FloorY + 40)
            {
                await Assert.That($"escaped at {x},{y},{z}").IsEqualTo("sealed");
                return;
            }
            foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
            {
                var next = (x + dx, y + dy, z + dz);
                if (world.GetBlock(next.Item1, next.Item2, next.Item3).Id != Blocks.Air) continue;
                if (seen.Add(next)) queue.Enqueue(next);
            }
        }
    }

    // ── what a storey stands on ────────────────────────────────────────────────────────────────────
    /// <summary>
    /// <b>A storey names the plate it stands on, not the one over it.</b> The course between two storeys is
    /// the ceiling of the lower seen from below and the floor of the upper seen from above, and a block has
    /// one identity — so the storey standing on it says what it is. Unbound it stays the house floor's own top
    /// material, and the ground storey's is the building's floor, which is why nothing it says reaches a plate
    /// at all.
    /// </summary>
    [Test]
    public async Task Each_storey_names_the_plate_it_stands_on_and_falls_back_to_the_floor()
    {
        var style = Stacked(3) with
        {
            Foundation = new Foundation { Plate = RoomPart.Of(new SolidMaterial(Blocks.Planks)) },
            Storeys =
            [
                new Storey { Clear = 3 },                       // the ground storey stands on the floor
                new Storey { Clear = 3, Deck = new SolidMaterial(Blocks.Cobblestone) },
                new Storey { Clear = 3 },                       // unbound: the floor's own material
            ],
        };
        var world = House(11, 9, style);
        var bases = style.StoreyFloors;

        // A cell of interior clear of the ladder, which stands in its own column through the whole stack.
        (int X, int Z) cell = (7, 6);
        var groundSlab = FloorY + bases[0] + style.ResolvedStoreys[0].Courses(topmost: false);
        var firstSlab = FloorY + bases[1] + style.ResolvedStoreys[1].Courses(topmost: false);

        await Assert.That(world.GetBlock(cell.X, groundSlab, cell.Z).Id).IsEqualTo(Blocks.Cobblestone);
        await Assert.That(world.GetBlock(cell.X, firstSlab, cell.Z).Id).IsEqualTo(Blocks.Planks);
    }

    /// <summary>
    /// <b>One storey divides the plate it stands on, and it is the one that named the material.</b> Its
    /// surface zones the course a player walks on and its deck fills the rest — one owner, so there is no
    /// question of which storey wins. Named the other way round the two came from different storeys and the
    /// upper one silently overrode the lower wherever it bothered to speak.
    /// </summary>
    [Test]
    public async Task A_storey_zones_the_plate_it_stands_on()
    {
        var style = Stacked(2) with
        {
            Storeys =
            [
                new Storey { Clear = 3 },
                new Storey
                {
                    Clear = 3,
                    Deck = new SolidMaterial(Blocks.Cobblestone),
                    Surface = new FloorSurface { Border = new SolidMaterial(Blocks.Bedrock), BorderWidth = 1 },
                },
            ],
        };
        var world = House(11, 9, style);
        var slab = FloorY + style.ResolvedStoreys[0].Courses(topmost: false);

        // Ring 1 is the border this storey asked for; the middle of the room is its deck.
        await Assert.That(world.GetBlock(1, slab, 1).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(world.GetBlock(7, slab, 6).Id).IsEqualTo(Blocks.Cobblestone);
    }

    /// <summary>A deck survives the snapshot a map keeps of its bound style. It is a material rather than a
    /// number, so nothing carries it but the converter that carries the rest of them.</summary>
    [Test]
    public async Task A_deck_survives_the_snapshot()
    {
        var style = Stacked(2) with
        {
            Storeys =
            [
                new Storey { Clear = 3 },
                new Storey { Clear = 3, Deck = new SolidMaterial(Blocks.Cobblestone) },
            ],
        };

        var read = HouseStyleJson.Deserialize(HouseStyleJson.Serialize(style));

        await Assert.That(read.Storeys[1].Deck).IsEqualTo(style.Storeys[1].Deck);
        await Assert.That(read.Storeys[0].Deck).IsNull();
        await Assert.That(read).IsEqualTo(style);
    }

    /// <summary>A roof terrace (§7.6): a parapet storey — one course of fence over two of air, with air at
    /// its corners too — under a flat lid laid in air. Nothing is stamped over the deck, so the height every
    /// caller reserves against has to be where the parapet is and not where the stack reserved to.</summary>
    [Test]
    public async Task A_terrace_reports_the_parapet_it_writes_rather_than_the_air_it_reserves()
    {
        var air = new SolidMaterial(Blocks.Air);
        var terrace = new HouseStyle
        {
            Storeys =
            [
                new Storey { Clear = 4 },
                new Storey
                {
                    Clear = 3,
                    Wall = new RoomPart(new BandStack(
                        [new Band(new SolidMaterial(Blocks.OakFence)), new Band(air, 2)]), 3),
                    Post = air,
                },
            ],
            Roof = new RoofStyle { Form = RoofForm.Flat, Body = air, Verge = air },
        };

        // Reserved: 5 courses for the ground storey with its slab, 3 for the parapet storey, a lid over that.
        await Assert.That(terrace.WallCourses).IsEqualTo(8);
        // Written: the parapet's one course, standing on the upper storey's own base.
        await Assert.That(terrace.HighestWallCourse).IsEqualTo(6);
        await Assert.That(terrace.TopCourse).IsEqualTo(6);
        await Assert.That(terrace.TopCourseOver(10, 10)).IsEqualTo(6);

        // And the stamp agrees: nothing at all stands over the parapet course.
        var world = House(11, 9, terrace);
        for (var y = FloorY + 7; y < FloorY + 20; y++)
            for (var x = -1; x <= 11; x++)
                for (var z = -1; z <= 9; z++)
                    await Assert.That(world.GetBlock(x, y, z).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>Corner posts are blocks like any other: a parapet storey that keeps its posts writes at its
    /// top course, so the reservation and the written height agree again.</summary>
    [Test]
    public async Task A_post_standing_through_a_storey_of_air_still_counts_as_written()
    {
        var posted = new HouseStyle
        {
            Storeys =
            [
                new Storey { Clear = 4 },
                new Storey
                {
                    Clear = 3,
                    Wall = new RoomPart(new BandStack(
                        [new Band(new SolidMaterial(Blocks.OakFence)),
                         new Band(new SolidMaterial(Blocks.Air), 2)]), 3),
                },
            ],
            Roof = new RoofStyle
            {
                Form = RoofForm.Flat,
                Body = new SolidMaterial(Blocks.Air), Verge = new SolidMaterial(Blocks.Air),
            },
        };

        await Assert.That(posted.HighestWallCourse).IsEqualTo(posted.WallCourses);
    }

    // ── the head course ────────────────────────────────────────────────────────────────────────────
    private static readonly TerrainMaterial LaidSpruce = new LaidLogMaterial(Blocks.Log, 1);
    private static readonly TerrainMaterial PlankWall = new SolidMaterial(Blocks.Planks, 1);

    /// <summary>A head is laid in the course a storey's slab already sits in, and the topmost storey spends
    /// one course more on its own: two storeys of three clear are 3+1 + 3 = 7 courses bare and 3+1 + 3+1 = 8
    /// headed.</summary>
    [Test]
    public async Task A_head_course_costs_a_course_on_the_topmost_storey_only()
    {
        await Assert.That(Stacked(2).WallCourses).IsEqualTo(7);
        await Assert.That((Stacked(2) with { Head = LaidSpruce }).WallCourses).IsEqualTo(8);
    }

    [Test]
    public async Task A_head_course_rings_every_storey_over_its_clear()
    {
        var style = Stacked(2) with { Wall = RoomPart.Of(PlankWall, 4), Post = null, Head = LaidSpruce };
        var world = House(9, 7, style);

        foreach (var head in new[] { FloorY + 4, FloorY + 8 })
        {
            for (var x = 0; x < 9; x++)
                foreach (var z in new[] { 0, 6 })
                    await Assert.That(world.GetBlock(x, head, z).Id).IsEqualTo(Blocks.Log);
            for (var z = 0; z < 7; z++)
                foreach (var x in new[] { 0, 8 })
                    await Assert.That(world.GetBlock(x, head, z).Id).IsEqualTo(Blocks.Log);
            await Assert.That(world.GetBlock(0, head - 1, 3).Id).IsEqualTo(Blocks.Planks);
        }
    }

    /// <summary>Unset, the wall's own stack carries on through the seam, its last band repeating.</summary>
    [Test]
    public async Task Without_a_head_the_wall_carries_on_through_the_seam()
    {
        var cobble = new SolidMaterial(Blocks.Cobblestone, 0);
        var style = Stacked(2) with
        {
            Wall = new RoomPart(new BandStack([new Band(PlankWall, 3), new Band(cobble, 1)]), 4), Post = null,
        };
        var world = House(9, 7, style);
        await Assert.That(world.GetBlock(0, FloorY + 4, 3).Id).IsEqualTo(Blocks.Cobblestone);
    }

    [Test]
    public async Task A_storey_names_its_own_head_or_takes_the_buildings()
    {
        var own = new LaidLogMaterial(Blocks.Log, 0);
        var style = Stacked(2) with
        {
            Head = LaidSpruce, Storeys = [new Storey { Clear = 3, Head = own }, new Storey { Clear = 3 }],
        };
        await Assert.That(style.ResolvedStoreys[0].Head).IsEqualTo(own);
        await Assert.That(style.ResolvedStoreys[1].Head).IsEqualTo(LaidSpruce);
    }
}
