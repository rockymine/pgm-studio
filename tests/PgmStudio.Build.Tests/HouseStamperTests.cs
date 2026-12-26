using PgmStudio.Build.Lay;
using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>
/// The house shell: a sill, posted walls, a gabled roof and a doorway. The load-bearing assertion is that the
/// building is <b>closed</b> — a roof drawn as one block per plan cell is easy to leave gaps in, and a gap is
/// invisible in a block count but obvious standing under it, so closure is tested by trying to escape the
/// house rather than by counting what was placed.
/// </summary>
public sealed class HouseStamperTests
{
    private const int FloorY = 64;

    private const int OakDoorBlock = 64;

    private static VoxelWorld House(int width, int depth, HouseStyle? style = null)
    {
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, width, depth)), FloorY, style ?? new HouseStyle());
        return world;
    }

    /// <summary>Whether air escapes the house from the inside — the test of a shell. Walks air in six
    /// directions from a cell just above the floor and reports whether it ever reaches beyond a box drawn
    /// generously around the building.</summary>
    private static bool Leaks(VoxelWorld world, int width, int depth, int reach = 6)
    {
        var start = (width / 2, FloorY + 1, depth / 2);
        var seen = new HashSet<BlockPlace> { start };
        var queue = new Queue<BlockPlace>([start]);
        while (queue.Count > 0)
        {
            var (x, y, z) = queue.Dequeue();
            if (x < -reach || x > width + reach || z < -reach || z > depth + reach || y > FloorY + 30) return true;
            foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
            {
                var next = (x + dx, y + dy, z + dz);
                if (world.GetBlock(next.Item1, next.Item2, next.Item3).Id != Blocks.Air) continue;
                if (seen.Add(next)) queue.Enqueue(next);
            }
        }
        return false;
    }

    [Test]
    public async Task The_ground_floor_inside_the_walls_is_floor_where_no_surface_is_stated()
    {
        var plan = new BuildingPlan(ColumnRect.FromSize(0, 0, 9, 7));
        var house = LaidHouse.Into(new VoxelWorld(), plan, FloorY, new HouseStyle());
        var parts = house.Parts.OfType<StampPart>().SelectMany(part => part.Blocks.Select(block => (part.Name, block)))
            .Where(laid => laid.block.Y == FloorY)
            .ToLookup(laid => laid.Name, laid => new Column(laid.block.X, laid.block.Z));
        var inside = plan.Cells.Except(plan.Walls).Select(cell => new Column(cell.X, cell.Z)).ToList();

        await Assert.That(parts[StampParts.Floor]).IsEquivalentTo(inside);
        await Assert.That(parts[StampParts.Foundation].Intersect(inside)).IsEmpty();
    }

    /// <summary>
    /// A roof laid in logs lies <b>along its ridge</b>, whichever way the ridge runs. The axis is a log's data
    /// nibble, so this is what separates a laid roof from a heap of upright logs showing a sawn face at every
    /// cell of the slope: the slope's own face travels along the ridge, and off a wall the ring underneath has
    /// no answer to give — it would lay every roof on one axis whatever shape the building is.
    /// </summary>
    [Test]
    [Arguments(13, 7)]   // wider than deep — the ridge runs along X
    [Arguments(7, 13)]   // deeper than wide — and the logs turn with it
    public async Task A_roof_laid_in_logs_lies_along_its_ridge(int width, int depth)
    {
        const int AlongX = 4, AlongZ = 8;
        var style = new HouseStyle
        {
            // The corner post is an upright oak log by default and the shell is what is under test, so it goes
            // — otherwise the posts answer this question too, in the axis a post is supposed to stand on.
            Post = new SolidMaterial(Blocks.Stone),
            Roof = new RoofStyle
            {
                Form = RoofForm.Gable, Pitch = 1, Overhang = 1,
                Body = new LaidLogMaterial(Blocks.Log, Spruce),
                Verge = new LaidLogMaterial(Blocks.Log, Spruce),
            },
        };
        var world = House(width, depth, style);

        var axes = new HashSet<int>();
        for (var x = -1; x <= width; x++)
            for (var z = -1; z <= depth; z++)
                for (var y = FloorY; y < FloorY + 30; y++)
                    if (world.GetBlock(x, y, z).Id == Blocks.Log)
                        axes.Add(world.GetBlock(x, y, z).Data & 0xC);

        await Assert.That(axes).IsNotEmpty();
        // One axis over the whole roof, and it is the long side's: a log turned the other way, or standing
        // upright, would put its sawn end out at the slope.
        await Assert.That(axes.Single()).IsEqualTo(width > depth ? AlongX : AlongZ);
    }

    [Test]
    [Arguments(11, 9, 1)]
    [Arguments(11, 10, 1)]      // even span — the ridge is two blocks wide
    [Arguments(11, 9, 2)]       // a steep pitch steps two courses at a time
    [Arguments(7, 13, 1)]       // deeper than wide — the ridge runs the other way
    [Arguments(5, 5, 1)]
    [Arguments(3, 3, 1)]        // the smallest house there is
    public async Task A_house_with_its_door_filled_is_sealed(int width, int depth, int pitch)
    {
        // A doorway is a hole on purpose, so closure is asked of a house whose door is glazed.
        var world = House(width, depth, new HouseStyle
        {
            Roof = new RoofStyle { Pitch = pitch },
            Doorway = new Doorway { Door = DoorMaterial.StainedGlass },
        });
        await Assert.That(Leaks(world, width, depth)).IsFalse();
    }

    [Test]
    public async Task A_wooden_door_seals_the_house()
    {
        var world = House(11, 9, new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.SpruceDoor } });
        await Assert.That(Leaks(world, 11, 9)).IsFalse();
    }

    /// <summary>A two-wide wooden door is a pair hung from outside: both lower halves face into the house, and
    /// each upper half hinges on the side away from the middle, so the pair opens from the centre.</summary>
    [Test]
    public async Task A_wooden_door_is_a_pair_facing_in_and_hinged_at_its_outer_sides()
    {
        var world = new VoxelWorld();
        var style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.SpruceDoor, Width = 2, Height = 3 } };
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 11, 9)), FloorY, style, doors: [new RoomDoor(Side.North, 4, 2)]);

        foreach (var x in new[] { 4, 5 })
        {
            await Assert.That(world.GetBlock(x, FloorY + 1, 0).Id).IsEqualTo(193);
            await Assert.That(world.GetBlock(x, FloorY + 1, 0).Data).IsEqualTo(BlockGeometry.DoorLower(Side.South));
            await Assert.That(world.GetBlock(x, FloorY + 2, 0).Id).IsEqualTo(193);
        }
        // Facing south into the house, the right hand is west: the west leaf hinges right, the east one left.
        await Assert.That(world.GetBlock(4, FloorY + 2, 0).Data).IsEqualTo(BlockGeometry.DoorUpper(hingeRight: true));
        await Assert.That(world.GetBlock(5, FloorY + 2, 0).Data).IsEqualTo(BlockGeometry.DoorUpper(hingeRight: false));
    }

    [Test]
    public async Task The_wall_stands_over_a_wooden_door()
    {
        var world = new VoxelWorld();
        var style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.OakDoor, Width = 2, Height = 4 } };
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 11, 9)), FloorY, style, doors: [new RoomDoor(Side.North, 4, 2)]);

        await Assert.That(world.GetBlock(4, FloorY + 2, 0).Id).IsEqualTo(64);
        await Assert.That(world.GetBlock(4, FloorY + 3, 0).Id).IsNotEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(4, FloorY + 3, 0).Id).IsNotEqualTo(64);
        await Assert.That(style.Doorway.Clearance).IsEqualTo(2m);
    }

    [Test]
    public async Task An_open_doorway_is_the_only_way_out()
    {
        // The same house with the door open must leak, or the doorway was never cut.
        var world = House(11, 9, new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } });
        await Assert.That(Leaks(world, 11, 9)).IsTrue();
    }

    [Test]
    public async Task The_four_corners_are_posts_and_the_sides_between_them_are_not()
    {
        var world = House(11, 9);
        foreach (var (x, z) in new[] { (0, 0), (10, 0), (0, 8), (10, 8) })
            await Assert.That(world.GetBlock(x, FloorY + 2, z).Id).IsEqualTo(Blocks.Log);

        await Assert.That(world.GetBlock(2, FloorY + 2, 0).Id).IsNotEqualTo(Blocks.Log);   // wall, clear of the door
        await Assert.That(world.GetBlock(0, FloorY + 2, 4).Id).IsNotEqualTo(Blocks.Log);
    }

    [Test]
    public async Task The_ridge_is_one_block_over_an_odd_span_and_two_over_an_even_one()
    {
        static int RidgeWidth(int depth)
        {
            var world = House(11, depth);
            var top = 0;
            for (var y = FloorY; y < FloorY + 30; y++)
                for (var z = -2; z < depth + 2; z++)
                    if (world.GetBlock(5, y, z).Id != Blocks.Air) top = Math.Max(top, y);
            var count = 0;
            for (var z = -2; z < depth + 2; z++) if (world.GetBlock(5, top, z).Id != Blocks.Air) count++;
            return count;
        }

        await Assert.That(RidgeWidth(9)).IsEqualTo(1);
        await Assert.That(RidgeWidth(10)).IsEqualTo(2);
    }

    [Test]
    [Arguments(1, 1)]
    [Arguments(1, 2)]
    [Arguments(2, 1)]
    public async Task The_slope_falls_by_its_pitch_every_block_out_including_the_overhang(int pitch, int overhang)
    {
        // The property a pair of magic coordinates cannot state: a gable is one angle from ridge to eave, and
        // the overhang is part of the slope rather than a lip tacked onto the end of it. Levelling the last
        // course with the wall line — the obvious way to seat the roof on the wall — runs the edge flat and is
        // exactly the defect this catches.
        var world = House(11, 9, new HouseStyle { Roof = new RoofStyle { Pitch = pitch, Overhang = overhang } });

        int? RoofTop(int z)
        {
            for (var y = FloorY + 25; y > FloorY; y--)
                if (world.GetBlock(5, y, z).Id != Blocks.Air) return y;
            return null;
        }

        var climb = new List<int>();
        for (var z = -overhang; z <= 4; z++)          // outer eave to ridge, along the middle of the building
        {
            var top = RoofTop(z);
            await Assert.That(top).IsNotNull();
            climb.Add(top!.Value);
        }
        for (var step = 1; step < climb.Count; step++)
            await Assert.That(climb[step] - climb[step - 1]).IsEqualTo(pitch);

        await Assert.That(RoofTop(-overhang - 1)).IsNull();     // and nothing past the eave
    }

    [Test]
    public async Task Nothing_is_written_below_the_sill()
    {
        var world = House(11, 9);
        for (var x = -3; x < 14; x++)
            for (var z = -3; z < 12; z++)
                await Assert.That(world.GetBlock(x, FloorY - 1, z).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_footprint_too_small_to_hold_walls_and_an_inside_builds_nothing()
    {
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 2, 9)), FloorY, new HouseStyle());
        for (var x = -2; x < 5; x++)
            for (var y = FloorY - 1; y < FloorY + 12; y++)
                for (var z = -2; z < 12; z++)
                    await Assert.That(world.GetBlock(x, y, z).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    [Arguments(11, 9)]
    [Arguments(11, 10)]
    [Arguments(7, 13)]
    public async Task A_slope_that_climbs_a_whole_block_is_laid_in_whole_blocks(int width, int depth)
    {
        // The defect a flood fill cannot see. A slab is a solid block to anything that walks air, but it fills
        // only the lower half of its cube, so a course of slabs stepping up a whole block leaves an open half
        // between every pair and the roof can be seen through. Asked of fullness, not of occupancy.
        var world = House(width, depth);
        for (var x = -2; x < width + 2; x++)
            for (var z = -2; z < depth + 2; z++)
                for (var y = FloorY + 1; y < FloorY + 20; y++)
                {
                    var id = world.GetBlock(x, y, z).Id;
                    if (id == Blocks.Air) continue;
                    if (y <= FloorY + new HouseStyle().Wall.Extent) continue;      // walls and gable, not roof
                    await Assert.That(Blocks.Is(id, BlockTag.Full)).IsTrue();
                }
    }

    [Test]
    [Arguments(RoofForm.Flat)]
    [Arguments(RoofForm.Gable)]
    [Arguments(RoofForm.Hip)]
    [Arguments(RoofForm.Shed)]
    [Arguments(RoofForm.Gambrel)]
    [Arguments(RoofForm.Saltbox)]
    public async Task Every_roof_form_closes_the_building_under_it(RoofForm form)
    {
        // The claim the height field is worth having for: six formulas, one loop, and none of them leaves the
        // house open. A hole is invisible in a block count and obvious standing under it, so closure is tested
        // by trying to escape rather than by counting what was placed.
        var world = House(11, 9, new HouseStyle
        {
            Roof = new RoofStyle { Form = form, Hole = false, Overhang = 2 },
            Doorway = new Doorway { Door = DoorMaterial.StainedGlass },
        });
        await Assert.That(Leaks(world, 11, 9)).IsFalse();
    }

    [Test]
    [Arguments(RoofForm.Gable, 1)]
    [Arguments(RoofForm.Hip, 1)]
    [Arguments(RoofForm.Shed, 1)]
    [Arguments(RoofForm.Gambrel, 2)]
    [Arguments(RoofForm.Saltbox, 1)]
    public async Task The_height_a_style_reserves_is_the_height_it_actually_builds_to(RoofForm form, int pitch)
    {
        // A caller clamps headroom against this and a preview draws to it, so a form whose reserved height and
        // built height disagree is a house cut off at the top of its own card.
        var style = new HouseStyle { Roof = new RoofStyle { Form = form, Pitch = pitch } };
        var world = House(11, 9, style);

        await Assert.That(Highest(world, 11, 9) - FloorY).IsEqualTo(style.TopCourseOver(11, 9));
    }

    [Test]
    [Arguments(RoofForm.Gable, Side.North)]
    [Arguments(RoofForm.Gable, Side.West)]
    [Arguments(RoofForm.Hip, Side.East)]
    [Arguments(RoofForm.Shed, Side.North)]
    [Arguments(RoofForm.Shed, Side.West)]
    [Arguments(RoofForm.Shed, Side.East)]
    [Arguments(RoofForm.Saltbox, Side.North)]
    [Arguments(RoofForm.Saltbox, Side.East)]
    [Arguments(RoofForm.Gambrel, Side.West)]
    public async Task The_reserved_height_follows_the_wall_the_doors_are_cut_through(RoofForm form, Side front)
    {
        // A shed and a saltbox fall toward the front, so their ridge climbs with the span perpendicular to that
        // wall — on this footprint 11 one way and 9 the other. Reserving against a fixed edge is short by the
        // difference, and a roof reserved short is clipped at the world ceiling instead of lowered. The
        // symmetric forms are here to hold the other half of the claim: that the front changes nothing for them.
        var style = new HouseStyle { Roof = new RoofStyle { Form = form, Pitch = 2 } };
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 11, 9)), FloorY, style, doors: [new RoomDoor(front, 4, 2)]);

        await Assert.That(Highest(world, 11, 9) - FloorY).IsEqualTo(style.TopCourseOver(11, 9, front));
    }

    [Test]
    [Arguments(RoofForm.Gable)]
    [Arguments(RoofForm.Hip)]
    [Arguments(RoofForm.Gambrel)]
    [Arguments(RoofForm.Shed)]
    [Arguments(RoofForm.Saltbox)]
    public async Task No_roof_climbs_with_the_long_side_of_a_building(RoofForm form)
    {
        // The same hall, roofed from an end wall and then from a side one. A gable, a hip and a gambrel are
        // measured across the shorter side and never saw the long one; a shed and a saltbox fall toward the
        // front, so before they were held to the short side the first of these stood three times the second.
        var style = new HouseStyle { Roof = new RoofStyle { Form = form, Pitch = 2 } };
        var fromTheEnd = new VoxelWorld();
        LaidHouse.Into(fromTheEnd, new BuildingPlan(ColumnRect.FromSize(0, 0, 24, 8)), FloorY, style, doors: [new RoomDoor(Side.West, 3, 2)]);
        var fromTheSide = new VoxelWorld();
        LaidHouse.Into(fromTheSide, new BuildingPlan(ColumnRect.FromSize(0, 0, 24, 8)), FloorY, style, doors: [new RoomDoor(Side.North, 3, 2)]);

        await Assert.That(Highest(fromTheEnd, 24, 8)).IsEqualTo(Highest(fromTheSide, 24, 8));

        // And the height that survives is the short side's, not the long one's: a 24x8 hall is never taller
        // than the same roof over an 8x8 shed of it.
        var square = new VoxelWorld();
        LaidHouse.Into(square, new BuildingPlan(ColumnRect.FromSize(0, 0, 8, 8)), FloorY, style, doors: [new RoomDoor(Side.West, 3, 2)]);
        await Assert.That(Highest(fromTheEnd, 24, 8) - FloorY).IsLessThanOrEqualTo(Highest(square, 8, 8) - FloorY);
    }

    /// <summary>The topmost course any block of the building occupies, read generously around it.</summary>
    private static int Highest(VoxelWorld world, int width, int depth)
    {
        var highest = FloorY;
        for (var x = -4; x < width + 4; x++)
            for (var z = -4; z < depth + 4; z++)
                for (var y = FloorY; y < FloorY + 60; y++)
                    if (world.GetBlock(x, y, z).Id != Blocks.Air) highest = Math.Max(highest, y);
        return highest;
    }

    [Test]
    public async Task A_bound_gable_faces_the_triangle_and_leaves_the_wall_below_it_alone()
    {
        // The classic look the wall's own stack cannot say: a timbered gable over a plain wall.
        var world = House(13, 9, new HouseStyle
        {
            Wall = RoomPart.Of(new SolidMaterial(Blocks.QuartzBlock), 5),
            Roof = new RoofStyle { Gable = new SolidMaterial(Blocks.Obsidian), Overhang = 0 },
        });

        // The triangle above the wall top is the gable's material...
        await Assert.That(world.GetBlock(0, FloorY + 7, 4).Id).IsEqualTo(Blocks.Obsidian);
        await Assert.That(world.GetBlock(12, FloorY + 7, 4).Id).IsEqualTo(Blocks.Obsidian);
        // ...and the wall below it is untouched, gable and wall being different parts of one building.
        await Assert.That(world.GetBlock(0, FloorY + 3, 4).Id).IsEqualTo(Blocks.QuartzBlock);
        // Nothing of it lands on the long walls, which a gable roof does not leave a triangle on.
        await Assert.That(world.GetBlock(6, FloorY + 7, 0).Id).IsNotEqualTo(Blocks.Obsidian);
    }

    [Test]
    public async Task An_unbound_gable_is_the_walls_top_course_and_not_the_next_one_in_its_stack()
    {
        // A stack longer than the wall it fills: the gable takes what actually tops the wall, not the course
        // the stack would have gone on to had the wall been taller. Naming the part changed nothing here — a
        // style that never binds it builds exactly what it always did.
        var stack = new RoomPart(new BandStack(
            [new Band(new SolidMaterial(Blocks.Cobblestone)),
             new Band(new SolidMaterial(Blocks.QuartzBlock)),
             new Band(new SolidMaterial(Blocks.Obsidian))]), 2);
        var world = House(13, 9, new HouseStyle
        {
            Wall = stack,
            Post = null,
            Roof = new RoofStyle { Overhang = 0 },
        });

        await Assert.That(world.GetBlock(0, FloorY + 2, 4).Id).IsEqualTo(Blocks.QuartzBlock);   // the wall's top
        await Assert.That(world.GetBlock(0, FloorY + 4, 4).Id).IsEqualTo(Blocks.QuartzBlock);   // the gable
        await Assert.That(world.GetBlock(0, FloorY + 4, 4).Id).IsNotEqualTo(Blocks.Obsidian);
    }

    private const int Spruce = 1, DarkOak = 5;

    // Every block of the rake — the roof's outer ring along the overhang at x = -1, which on a shed climbs
    // with the slope, so the cubes and the half courses between them all stand in this one column plane.
    private static List<(int Id, int Data)> Rake(VoxelWorld world) =>
        [.. from z in Enumerable.Range(-1, 12)
            from y in Enumerable.Range(FloorY, 24)
            let block = world.GetBlock(-1, y, z)
            where block.Id != Blocks.Air
            select block];

    /// <summary><b>A half course is cut from whatever that column is cut from.</b> A roof stepping in halves
    /// alternates a cube and a slab up the slope, and the trim along its rake is only on the cubes if the slab
    /// is written from the body — so a dark oak verge over a spruce roof comes out dark oak, spruce, dark oak,
    /// spruce all the way up, which reads as neither material. `opus5-scarrow-delph`'s `winder` is that roof.
    /// </summary>
    [Test]
    public async Task A_stepped_roofs_verge_carries_its_own_slab()
    {
        // Spruce body stepping in a spruce slab, dark oak verge — the material pair the corpus board used.
        var world = House(13, 9, new HouseStyle
        {
            Roof = new RoofStyle
            {
                Form = RoofForm.Shed, Slab = Blocks.WoodenSlab, SlabData = Spruce, RidgeCap = false,
                Body = new SolidMaterial(Blocks.Planks, Spruce),
                Verge = new SolidMaterial(Blocks.Planks, DarkOak),
            },
        });

        // The rake: the roof's outer ring along the overhang at x = -1, climbing with the shed. Every block
        // in it — cube and half course alike — is dark oak; before, the half courses were the body's spruce.
        var rake = Rake(world);

        await Assert.That(rake.Count).IsGreaterThan(2).Because("the rake has cubes and half courses in it");
        foreach (var (id, data) in rake)
            await Assert.That(Blocks.CutFrom(id, data)).IsEqualTo("dark oak");
        await Assert.That(rake.Any(block => Blocks.Is(block.Id, BlockTag.Slab))).IsTrue()
            .Because("a stepped roof puts a half course in every rake column");
    }

    /// <summary>And a verge with no slab of its own keeps the body's, because no slab is cut from a log. The
    /// alternative would be a gap in the rake, which is worse than a course of the wrong wood.</summary>
    [Test]
    public async Task A_verge_with_no_slab_of_its_own_keeps_the_bodys()
    {
        var world = House(13, 9, new HouseStyle
        {
            Roof = new RoofStyle
            {
                Form = RoofForm.Shed, Slab = Blocks.WoodenSlab, SlabData = Spruce, RidgeCap = false,
                Body = new SolidMaterial(Blocks.Planks, Spruce),
                Verge = new SolidMaterial(Blocks.Log, Spruce),          // a bare log: no slab is cut from one
            },
        });

        var slabs = Rake(world).Where(block => Blocks.Is(block.Id, BlockTag.Slab)).ToList();

        await Assert.That(slabs.Count).IsGreaterThan(0);
        foreach (var (id, data) in slabs)
            await Assert.That((id, data & 7)).IsEqualTo((Blocks.WoodenSlab, Spruce));
    }

    private const int DarkOakStairs = 164;

    /// <summary>The topmost block of a column and the course it is at.</summary>
    private static (int Y, int Id, int Data) Top(VoxelWorld world, int x, int z)
    {
        for (var y = FloorY + 40; y > FloorY; y--)
            if (world.GetBlock(x, y, z) is { Id: not Blocks.Air } block) return (y, block.Id, block.Data);
        return (FloorY, Blocks.Air, 0);
    }

    /// <summary>An oak gable over a 13 × 9 plan: the ridge runs along x, so the slopes climb in z toward
    /// z 4, with a dark oak verge.</summary>
    private static HouseStyle StairRoof(double wear = 0) => new()
    {
        Roof = new RoofStyle
        {
            Form = RoofForm.Gable, Stair = Blocks.OakStairs, Wear = wear, RidgeCap = false,
            Body = new SolidMaterial(Blocks.Planks, 0),
            Verge = new SolidMaterial(Blocks.Planks, DarkOak),
        },
        Doorway = new Doorway { Door = DoorMaterial.StainedGlass },        // closure is asked of a glazed door
    };

    /// <summary><b>A stair roof steps in stairs climbing toward its ridge</b>: every column of the slope tops
    /// out in the body's stair facing the ridge, the rim's in the verge's own stair, and the ridge itself — with
    /// nothing higher beside it — in a whole block. It is still a shell.</summary>
    [Test]
    public async Task A_stair_roof_climbs_in_stairs_toward_its_ridge()
    {
        var world = House(13, 9, StairRoof());

        for (var x = 1; x <= 11; x++)
        {
            for (var z = 0; z <= 3; z++)
                await Assert.That(Top(world, x, z)).IsEqualTo((Top(world, x, z).Y, Blocks.OakStairs, Blocks.StairSouth));
            for (var z = 5; z <= 8; z++)
                await Assert.That(Top(world, x, z)).IsEqualTo((Top(world, x, z).Y, Blocks.OakStairs, Blocks.StairNorth));
            await Assert.That(Blocks.Is(Top(world, x, 4).Id, BlockTag.Stair)).IsFalse();
        }
        await Assert.That(Top(world, 6, -1).Id).IsEqualTo(DarkOakStairs);
        await Assert.That(Top(world, -1, 2).Id).IsEqualTo(DarkOakStairs);
        await Assert.That(Leaks(world, 13, 9)).IsFalse();
    }

    /// <summary><b>A ridge one block wide is a slab, and two blocks wide is two stairs meeting.</b> A whole block
    /// on a single ridge stands too sharp; the slab finishes it, and at the gable a stair hung upside down sits
    /// under it facing out of the end — its step toward the viewer, its raised half back under the roof. On a
    /// ridge two blocks wide each half climbs toward the other.</summary>
    [Test]
    public async Task A_stair_roofs_ridge_is_a_slab_on_one_block_and_two_stairs_on_two()
    {
        var single = House(13, 9, StairRoof());
        var ridge = Top(single, 6, 4);
        await Assert.That(ridge.Id).IsEqualTo(Blocks.WoodenSlab);
        await Assert.That(ridge.Data).IsEqualTo(0);
        var west = Top(single, -1, 4);
        await Assert.That(Blocks.Is(west.Id, BlockTag.Slab)).IsTrue();
        await Assert.That(single.GetBlock(-1, west.Y - 1, 4))
            .IsEqualTo((DarkOakStairs, Blocks.StairEast | Blocks.StairUpsideDown));
        var east = Top(single, 13, 4);
        await Assert.That(single.GetBlock(13, east.Y - 1, 4))
            .IsEqualTo((DarkOakStairs, Blocks.StairWest | Blocks.StairUpsideDown));

        var paired = House(13, 10, StairRoof());
        await Assert.That(Top(paired, 6, 4)).IsEqualTo((Top(paired, 6, 4).Y, Blocks.OakStairs, Blocks.StairSouth));
        await Assert.That(Top(paired, 6, 5)).IsEqualTo((Top(paired, 6, 4).Y, Blocks.OakStairs, Blocks.StairNorth));
        await Assert.That(Leaks(paired, 13, 10)).IsFalse();
    }

    /// <summary><b>Under the rake hangs the same stair upside down and turned the other way</b>, so the verge
    /// has one block of depth all the way up — except the lowest course of each slope, which has nothing below
    /// it to meet. The verge overhang at x −1 is where it shows.</summary>
    [Test]
    public async Task A_stair_roofs_rake_has_an_upturned_stair_under_every_course_but_the_lowest()
    {
        var world = House(13, 9, StairRoof());

        for (var z = 0; z <= 3; z++)
        {
            var (y, _, _) = Top(world, -1, z);
            await Assert.That(world.GetBlock(-1, y - 1, z))
                .IsEqualTo((DarkOakStairs, Blocks.StairNorth | Blocks.StairUpsideDown));
        }
        for (var z = 5; z <= 8; z++)
        {
            var (y, _, _) = Top(world, -1, z);
            await Assert.That(world.GetBlock(-1, y - 1, z))
                .IsEqualTo((DarkOakStairs, Blocks.StairSouth | Blocks.StairUpsideDown));
        }
        foreach (var z in (int[])[-1, 9])
            await Assert.That(world.GetBlock(-1, Top(world, -1, z).Y - 1, z).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary><b>A slab roof's rake is one block deep throughout</b>: under every half course hanging past
    /// the gable but the lowest is the upper half of the course below, so the band no longer alternates half a
    /// block and a whole one.</summary>
    [Test]
    public async Task A_slab_roofs_rake_is_one_block_deep()
    {
        var world = House(13, 9, new HouseStyle
        {
            Roof = new RoofStyle
            {
                Form = RoofForm.Shed, Slab = Blocks.WoodenSlab, SlabData = Spruce, RidgeCap = false,
                Body = new SolidMaterial(Blocks.Planks, Spruce),
                Verge = new SolidMaterial(Blocks.Planks, DarkOak),
            },
        });

        var halves = Enumerable.Range(-1, 12)
            .Select(z => (Z: z, Top: Top(world, -1, z)))
            .Where(column => Blocks.Is(column.Top.Id, BlockTag.Slab))
            .ToList();
        await Assert.That(halves.Count).IsGreaterThan(2);
        var lowest = halves.MinBy(column => column.Top.Y);
        foreach (var (z, (y, id, data)) in halves.Where(column => column.Z != lowest.Z))
            await Assert.That(world.GetBlock(-1, y - 1, z)).IsEqualTo((id, data | Blocks.SlabUpperHalf));
    }

    /// <summary><b>A worn roof shows grain and crumble, and the same wear every time it is stamped.</b> Some of
    /// the slope's stairs are whole blocks of the body, some of the rim's are the verge's slab, and a worn roof
    /// is still a shell; an unworn one has none of either.</summary>
    [Test]
    public async Task A_worn_stair_roof_lays_some_blocks_and_slabs_and_wears_alike_each_time()
    {
        var worn = House(13, 9, StairRoof(wear: 0.3));
        var again = House(13, 9, StairRoof(wear: 0.3));
        var true_ = House(13, 9, StairRoof());

        var slope = (from x in Enumerable.Range(1, 11) from z in Enumerable.Range(0, 9) where z != 4 select (x, z)).ToList();
        var rim = Enumerable.Range(-1, 15).Select(x => (X: x, Z: -1)).ToList();
        int Cubes(VoxelWorld world) => slope.Count(cell => Top(world, cell.x, cell.z).Id == Blocks.Planks);
        int Slabs(VoxelWorld world) => rim.Count(cell => Blocks.Is(Top(world, cell.X, cell.Z).Id, BlockTag.Slab));

        await Assert.That(Cubes(worn)).IsGreaterThan(slope.Count / 10);
        await Assert.That(Cubes(worn)).IsLessThan(slope.Count / 2);
        await Assert.That(Slabs(worn)).IsGreaterThan(0);
        await Assert.That(Cubes(true_)).IsEqualTo(0);
        await Assert.That(Slabs(true_)).IsEqualTo(0);
        foreach (var (x, z) in slope) await Assert.That(Top(again, x, z)).IsEqualTo(Top(worn, x, z));
        await Assert.That(Leaks(worn, 13, 9)).IsFalse();
    }

    [Test]
    public async Task A_ridge_cap_lays_the_line_the_slopes_meet_on_in_the_verge()
    {
        var capped = House(11, 9, new HouseStyle
        {
            Roof = new RoofStyle
            {
                RidgeCap = true,
                Verge = new SolidMaterial(Blocks.Obsidian),
            },
        });
        var plain = House(11, 9, new HouseStyle
        {
            Roof = new RoofStyle { Verge = new SolidMaterial(Blocks.Obsidian) },
        });

        var ridge = FloorY + new HouseStyle().TopCourseOver(11, 9);
        await Assert.That(capped.GetBlock(5, ridge, 4).Id).IsEqualTo(Blocks.Obsidian);
        await Assert.That(plain.GetBlock(5, ridge, 4).Id).IsNotEqualTo(Blocks.Obsidian);
    }

    [Test]
    public async Task A_floor_is_zoned_from_the_walls_inward()
    {
        var world = House(13, 13, new HouseStyle
        {
            Foundation = new Foundation
            {
                Surface = new FloorSurface
                {
                    Border = new SolidMaterial(Blocks.Obsidian),
                    Field = new SolidMaterial(Blocks.QuartzBlock),
                    Inlay = new SolidMaterial(Blocks.GoldBlock),
                    BorderWidth = 2,
                    InlayInset = 4,
                },
            },
        });

        // Ring 0 is the wall line and is the floor part's, not the surface's: the walls stand on it.
        await Assert.That(world.GetBlock(0, FloorY, 6).Id).IsNotEqualTo(Blocks.Obsidian);
        await Assert.That(world.GetBlock(2, FloorY, 6).Id).IsEqualTo(Blocks.Obsidian);      // ring 2 — border
        await Assert.That(world.GetBlock(3, FloorY, 6).Id).IsEqualTo(Blocks.QuartzBlock);   // ring 3 — field
        await Assert.That(world.GetBlock(6, FloorY, 6).Id).IsEqualTo(Blocks.GoldBlock);     // ring 6 — inlay
    }

    [Test]
    public async Task A_style_with_no_floor_zones_leaves_the_floor_part_showing()
    {
        var world = House(11, 9);
        var (id, _) = new HouseStyle().Foundation.Deck.Resolve(
            new BucketContext(5, FloorY, 4, TerrainBucket.Fill, 0));
        await Assert.That(world.GetBlock(5, FloorY, 4).Id).IsEqualTo(id);
    }

    [Test]
    public async Task A_porch_is_taken_out_of_the_footprint_and_never_added_to_it()
    {
        // The footprint comes from the piece and a style may not change it (WX1), so the walls stand back and
        // the strip they gave up becomes the deck. Nothing is written outside the footprint but the sill.
        var world = House(13, 11, new HouseStyle { Porch = new PorchStyle { Depth = 3 } });

        var standing = 0;
        for (var x = 0; x < 13; x++)
        {
            if (world.GetBlock(x, FloorY + 3, 0).Id != Blocks.Air) standing++;              // the front wall's line
            await Assert.That(world.GetBlock(x, FloorY, 0).Id).IsNotEqualTo(Blocks.Air);    // still floored
        }
        // Only the deck's posts stand on that line now — a 13-wide deck carries four, none of them a wall.
        await Assert.That(standing).IsEqualTo(4);
        // The wall now stands three blocks back, on the deck's inner line — read clear of the doorway,
        // which is centred on it.
        await Assert.That(world.GetBlock(2, FloorY + 3, 3).Id).IsNotEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_porch_carries_the_doorway_onto_the_wall_it_moved()
    {
        var world = House(13, 11, new HouseStyle
        {
            Porch = new PorchStyle { Depth = 2 },
            Doorway = new Doorway { Door = DoorMaterial.Air },
        });
        var open = 0;
        for (var x = 1; x < 12; x++) if (world.GetBlock(x, FloorY + 1, 2).Id == Blocks.Air) open++;
        await Assert.That(open).IsEqualTo(2);
    }

    [Test]
    public async Task A_porch_keeps_its_deck_walkable_and_its_rail_open_in_front_of_the_door()
    {
        var style = new HouseStyle
        {
            Porch = new PorchStyle { Depth = 2 },
            Doorway = new Doorway { Door = DoorMaterial.Air },
        };
        var world = House(13, 11, style);

        // The canopy clears the doorway it fronts rather than closing it.
        for (var y = FloorY + 1; y <= FloorY + Math.Max(3, style.Doorway.Height); y++)
            await Assert.That(world.GetBlock(6, y, 0).Id).IsEqualTo(Blocks.Air);

        // The rail runs the deck's open edges and breaks where the door's own run crosses it.
        await Assert.That(world.GetBlock(3, FloorY + 1, 0).Id).IsEqualTo(Blocks.OakFence);
        await Assert.That(world.GetBlock(6, FloorY + 1, 0).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>A style asked for a building and a porch; half a building is neither, so the porch is trimmed
    /// to what the room can spare — and where the room can spare nothing, there is no porch. What it may spare
    /// down to is <see cref="HouseDesign.LeastBodyAcross"/>: two walls and two blocks of inside, which is the
    /// same floor `DR-SIZE` holds a whole footprint to. Left at three the porch could take a 5×5 house down to
    /// a wall, an inside one block deep, and a wall — a building nobody enters.</summary>
    [Test]
    public async Task A_porch_gives_way_to_the_room_behind_it_rather_than_the_other_way_round()
    {
        // 11 wide, 9 deep, porch on the -z wall: the deck is trimmed to 5 and the walls keep 4 — z 5 and z 8
        // are the two walls, z 6 and z 7 the inside between them.
        var deep = House(11, 9, new HouseStyle { Porch = new PorchStyle { Depth = 8 } });
        await Assert.That(deep.GetBlock(1, FloorY + 3, 5).Id).IsNotEqualTo(Blocks.Air);    // the front wall
        await Assert.That(deep.GetBlock(1, FloorY + 3, 8).Id).IsNotEqualTo(Blocks.Air);    // and the back one
        await Assert.That(deep.GetBlock(1, FloorY + 3, 6).Id).IsEqualTo(Blocks.Air);       // two blocks of inside
        await Assert.That(deep.GetBlock(1, FloorY + 3, 7).Id).IsEqualTo(Blocks.Air);

        var narrow = House(9, 3, new HouseStyle
        {
            Porch = new PorchStyle { Depth = 4 },
            Doorway = new Doorway { Door = DoorMaterial.StainedGlass },
        });
        await Assert.That(Leaks(narrow, 9, 3)).IsFalse();
        await Assert.That(narrow.GetBlock(1, FloorY + 2, 0).Id).IsNotEqualTo(Blocks.Air);  // front wall still there
    }

    /// <summary>A canopy that names its own material is laid in it throughout, which is what a porch roof of one
    /// block on a house trimmed in another needs; one that names none wears the house roof's body, with the
    /// verge along its ridge where the house roof is capped. Read over the deck's outer half and its eave,
    /// above the posts, which no other part of the building reaches.</summary>
    [Test]
    public async Task A_porch_canopy_is_laid_in_its_own_material_where_it_names_one()
    {
        static HashSet<(int Id, int Data)> Canopy(TerrainMaterial? canopy)
        {
            var world = House(13, 11, new HouseStyle
            {
                Roof = new RoofStyle
                {
                    Body = new SolidMaterial(Blocks.Planks, 1), Verge = new SolidMaterial(Blocks.Planks, 5), RidgeCap = true,
                },
                Porch = new PorchStyle { Depth = 2, Canopy = canopy },
                Doorway = new Doorway { Door = DoorMaterial.Air },
            });
            var laid = new HashSet<(int Id, int Data)>();
            for (var x = 0; x < 13; x++)
                for (var z = -1; z <= 0; z++)
                    for (var y = FloorY + 1; y < FloorY + 16; y++)
                        if (world.GetBlock(x, y, z) is { Id: not (Blocks.Air or Blocks.Log or Blocks.OakFence) } block)
                            laid.Add((block.Id, block.Data));
            return laid;
        }

        await Assert.That(Canopy(new SolidMaterial(98)).ToList()).IsEquivalentTo([(98, 0)]);
        await Assert.That(Canopy(canopy: null).ToList()).IsEquivalentTo([(Blocks.Planks, 1), (Blocks.Planks, 5)]);
    }

    [Test]
    public async Task A_porch_sits_at_porch_height_however_tall_the_building_behind_it_is()
    {
        // The canopy is seated by its own lowest course clearing the doorway, not by the eave overhead. Seating
        // it under the eave is the same answer on a house and absurd on a tower, where it would ride the wall
        // up and leave a colonnade over a door open to the sky.
        static int CanopyTop(int wallExtent)
        {
            var world = House(13, 11, new HouseStyle
            {
                Wall = RoomPart.Of(new SolidMaterial(Blocks.Cobblestone), wallExtent),
                Porch = new PorchStyle { Depth = 2 },
                Doorway = new Doorway { Door = DoorMaterial.Air },
            });
            var top = 0;
            for (var x = 1; x < 12; x++)
                for (var y = FloorY + 1; y < FloorY + 40; y++)
                    if (world.GetBlock(x, y, 0).Id != Blocks.Air) top = Math.Max(top, y - FloorY);
            return top;
        }

        // A five-course house and a twenty-four-course tower wear the same porch at the same height.
        var house = CanopyTop(5);
        await Assert.That(house).IsEqualTo(6);
        foreach (var extent in new[] { 3, 8, 12, 24 })
            await Assert.That(CanopyTop(extent)).IsEqualTo(house);
    }

    [Test]
    public async Task A_porch_leaves_the_way_out_of_its_doorway_walkable()
    {
        // The invariant the seating rule exists for, at every wall height: the two courses a player occupies
        // stepping out of the door and off the deck are clear of the canopy over them.
        foreach (var extent in new[] { 3, 4, 5, 8, 24 })
        {
            var world = House(13, 11, new HouseStyle
            {
                Wall = RoomPart.Of(new SolidMaterial(Blocks.Cobblestone), extent),
                Porch = new PorchStyle { Depth = 2 },
                Doorway = new Doorway { Door = DoorMaterial.Air },
            });
            for (var z = 0; z <= 2; z++)                       // off the deck, across it, and the doorway itself
                for (var y = FloorY + 1; y <= FloorY + 2; y++)
                    await Assert.That(world.GetBlock(6, y, z).Id).IsEqualTo(Blocks.Air);
        }
    }

    [Test]
    public async Task A_tower_is_a_tall_wall_and_nothing_else()
    {
        // Height is the wall part's extent and its last course holds, so a tower needs no form of its own —
        // and a hip over a square footprint comes to a point, which is the cap one wants.
        var style = new HouseStyle
        {
            Wall = RoomPart.Of(new SolidMaterial(Blocks.Cobblestone), 24),
            Roof = new RoofStyle { Form = RoofForm.Hip },
            Doorway = new Doorway { Door = DoorMaterial.StainedGlass },
        };
        var world = House(5, 5, style);

        await Assert.That(Leaks(world, 5, 5)).IsFalse();

        var highest = FloorY;
        for (var x = -3; x < 8; x++)
            for (var z = -3; z < 8; z++)
                for (var y = FloorY; y < FloorY + 40; y++)
                    if (world.GetBlock(x, y, z).Id != Blocks.Air) highest = Math.Max(highest, y);
        await Assert.That(highest - FloorY).IsEqualTo(style.TopCourseOver(5, 5));
    }

    [Test]
    public async Task A_house_with_windows_and_a_porch_is_still_sealed()
    {
        var world = House(13, 11, new HouseStyle
        {
            Windows = WindowStyle.Glazed,
            Porch = new PorchStyle { Depth = 2 },
            Foundation = new Foundation { Surface = new FloorSurface { Border = new SolidMaterial(Blocks.Obsidian) } },
            Roof = new RoofStyle { Form = RoofForm.Gambrel },
            Doorway = new Doorway { Door = DoorMaterial.StainedGlass },
        });
        await Assert.That(Leaks(world, 13, 11)).IsFalse();
    }

    [Test]
    public async Task A_one_wide_doorway_holds_a_door_and_an_unstated_one_is_two_wide()
    {
        // One wide is a door rather than a gap: an oak leaf stands in it where the style's door is not a leaf.
        var single = House(11, 9, new HouseStyle { Doorway = new Doorway { Width = 1, Height = 1 } });
        var leaves = new List<(int X, int Y)>();
        var open = 0;
        for (var x = 1; x < 10; x++)
            for (var y = FloorY + 1; y <= FloorY + 4; y++)
            {
                var block = single.GetBlock(x, y, 0).Id;
                if (block == OakDoorBlock) leaves.Add((x, y));
                if (block == Blocks.Air) open++;
            }
        await Assert.That(leaves.Select(cell => cell.X).Distinct().Count()).IsEqualTo(1);
        await Assert.That(leaves.Select(cell => cell.Y)).IsEquivalentTo(new[] { FloorY + 1, FloorY + 2 });
        await Assert.That(open).IsEqualTo(0).Because("the leaf fills the opening and the wall stands over it");

        var unstated = House(11, 9, new HouseStyle { Doorway = new Doorway { Height = 3 } });
        var gap = new List<(int X, int Y)>();
        for (var x = 1; x < 10; x++)
            for (var y = FloorY + 1; y <= FloorY + 4; y++)
                if (unstated.GetBlock(x, y, 0).Id == Blocks.Air) gap.Add((x, y));
        await Assert.That(gap.Select(cell => cell.X).Distinct().Count()).IsEqualTo(Doorway.DefaultWidth);
        await Assert.That(gap.Select(cell => cell.Y).Distinct().Count()).IsEqualTo(3);
    }

    [Test]
    public async Task A_frame_door_one_wide_holds_a_door_whatever_the_style_fills_it_with()
    {
        var world = new VoxelWorld();
        var style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.StainedGlassPane, Height = 3 } };
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 11, 9)), FloorY, style, doors: [new RoomDoor(Side.North, 5, 1)]);

        await Assert.That(world.GetBlock(5, FloorY + 1, 0).Id).IsEqualTo(OakDoorBlock);
        await Assert.That(world.GetBlock(5, FloorY + 2, 0).Id).IsEqualTo(OakDoorBlock);
        await Assert.That(world.GetBlock(5, FloorY + 3, 0).Id).IsNotEqualTo(Blocks.Air);
    }

    [Test]
    public async Task The_beams_run_two_log_ends_out_of_every_corner()
    {
        // In plan the seam reads as a hash: the walls are the square in the middle and eight ends stand
        // outside it, one along each axis at each of the four corners. Each shows its sawn end, which is what
        // the end of a log is.
        var style = new HouseStyle
        {
            Storeys = [new Storey { Clear = 3 }, new Storey { Clear = 3 }],
            Beams = new BeamStyle { Block = Blocks.Log, Data = 0, Reach = 1 },
        };
        var world = House(7, 9, style);
        var seam = FloorY + 4;                                  // three clear plus the slab over them

        var ends = 0;
        for (var x = -2; x < 9; x++)
            for (var z = -2; z < 11; z++)
            {
                var outside = x is < 0 or > 6 || z is < 0 or > 8;
                if (world.GetBlock(x, seam, z).Id != Blocks.Log || !outside) continue;
                ends++;
                // Lying along the axis it runs out on, so the face pointing away from the building is sawn.
                var axis = world.GetBlock(x, seam, z).Data >> 2;
                await Assert.That(axis).IsEqualTo(x is < 0 or > 6 ? 1 : 2);
            }
        await Assert.That(ends).IsEqualTo(8);
    }

    /// <summary>The claim a dressing-placed building's <c>PlacementClaim</c> rests on: every block a stamp writes
    /// lands inside <see cref="HouseStamper.StampedExtent"/>, over the overhang, the beam ends and the porch
    /// together — and the wall rectangle alone is <b>not</b> enough, which is the bug this guards against. Proved
    /// by construction rather than by one style: overhang, beam reach and a porch are each varied past the plain
    /// wall footprint, so a caller reading only the wall rectangle would miss real, intentionally-placed blocks
    /// in every case below.</summary>
    [Test]
    [Arguments(1, 0, false)]
    [Arguments(3, 0, false)]      // a deep overhang, no beams
    [Arguments(1, 4, true)]       // beams reaching further than the overhang, plus a porch
    [Arguments(0, 2, false)]      // overhang asked for zero — the sill's own one-block margin still applies
    public async Task Every_block_a_stamp_writes_lands_inside_its_stamped_extent(int overhang, int beamReach, bool porch)
    {
        const int width = 11, depth = 9;
        var style = new HouseStyle
        {
            Storeys = [new Storey { Clear = 3 }, new Storey { Clear = 3 }],
            Beams = beamReach > 0 ? new BeamStyle { Block = Blocks.Log, Reach = beamReach } : new BeamStyle { Block = -1 },
            Porch = porch ? new PorchStyle { Depth = 2 } : null,
            Roof = new RoofStyle { Overhang = overhang },
        };
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, width, depth)), FloorY, style);

        var (minX, minZ, maxX, maxZ) = HouseStamper.StampedExtent(ColumnRect.FromSize(0, 0, width, depth), style);

        // The extent is a real bound, not a vacuous one: something stands strictly outside the plain wall
        // rectangle, which is exactly the ground a claim of the wall rect alone would miss.
        var sawOutsideWalls = false;
        for (var x = minX - 3; x <= maxX + 3; x++)
            for (var z = minZ - 3; z <= maxZ + 3; z++)
                for (var y = FloorY - 1; y < FloorY + 25; y++)
                {
                    if (world.GetBlock(x, y, z).Id == Blocks.Air) continue;
                    var insideWalls = x is >= 0 and < width && z is >= 0 and < depth;
                    if (!insideWalls) sawOutsideWalls = true;
                    await Assert.That(x).IsGreaterThanOrEqualTo(minX);
                    await Assert.That(x).IsLessThanOrEqualTo(maxX);
                    await Assert.That(z).IsGreaterThanOrEqualTo(minZ);
                    await Assert.That(z).IsLessThanOrEqualTo(maxZ);
                }
        await Assert.That(sawOutsideWalls).IsTrue();
    }

    [Test]
    public async Task A_building_that_asks_for_no_beams_writes_nothing_outside_its_walls()
    {
        // The beams are the one thing a house lays past its own footprint, so a style naming none has to leave
        // the ring around it exactly as it found it — that is the invariant the rest of the stamper keeps.
        var style = new HouseStyle
        {
            Storeys = [new Storey { Clear = 3 }, new Storey { Clear = 3 }],
            Roof = new RoofStyle { Overhang = 0 },
        };
        var world = House(7, 9, style);

        for (var x = -1; x < 8; x++)
            for (var z = -1; z < 10; z++)
                if (x is < 0 or > 6 || z is < 0 or > 8)
                    for (var y = FloorY + 1; y < FloorY + 20; y++)
                        await Assert.That(world.GetBlock(x, y, z).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_gable_window_is_cut_once_per_face_and_only_where_there_is_a_gable_to_cut()
    {
        // A gable is a triangle, so the middle is the one place a window certainly fits — one per face and
        // centred, where a wall takes as many as its run will hold.
        var style = new HouseStyle
        {
            Wall = RoomPart.Of(new SolidMaterial(Blocks.Planks), 5),
            Roof = new RoofStyle
            {
                Form = RoofForm.Gable,
                Pitch = 2,
                GableWindows = new WindowStyle { Form = WindowForm.Pane, Block = Blocks.GlassPane, Width = 2, Height = 2, Sill = 1 },
            },
        };
        var world = House(11, 9, style);
        var wallTop = FloorY + 5;

        // The slope is taken across the shorter side, which here is z — so the two z walls are the eaves, the
        // ridge runs along x, and the gable triangles stand on the two x walls. A pane on an eave wall would
        // be a window cut into thin air above it.
        var onGables = Panes(world, Side.West, 11, 9, wallTop) + Panes(world, Side.East, 11, 9, wallTop);
        var onSlopes = Panes(world, Side.North, 11, 9, wallTop) + Panes(world, Side.South, 11, 9, wallTop);

        await Assert.That(onGables).IsEqualTo(8);      // two faces, 2x2 each
        await Assert.That(onSlopes).IsEqualTo(0);
    }

    [Test]
    public async Task A_small_gable_takes_a_small_window_and_refuses_a_larger_one()
    {
        // A gable narrows as it rises, so a window that technically lands on gable can still run hard into the
        // slope above it and leave the face as a hole with a rim. This face is five cells at its base and three
        // a course up: it carries one cell in the middle and not a two-by-two.
        var wall = RoomPart.Of(new SolidMaterial(Blocks.Planks), 5);
        var open = new WindowStyle { Form = WindowForm.Open, Width = 1, Height = 1, Sill = 2 };
        var wallTop = FloorY + 5;

        var small = House(7, 9, new HouseStyle
        {
            Wall = wall,
            Roof = new RoofStyle
            {
                Form = RoofForm.Gable,
                Pitch = 1,
                GableWindows = open,
            },
        });
        var large = House(7, 9, new HouseStyle
        {
            Wall = wall,
            Roof = new RoofStyle
            {
                Form = RoofForm.Gable,
                Pitch = 1,
                GableWindows = open with { Width = 2, Height = 2, Sill = 1 },
            },
        });

        // The one cell it does carry, dead centre of the triangle with gable either side of it.
        await Assert.That(small.GetBlock(3, wallTop + 2, 0).Id).IsEqualTo(Blocks.Air);
        await Assert.That(small.GetBlock(2, wallTop + 2, 0).Id).IsNotEqualTo(Blocks.Air);
        await Assert.That(small.GetBlock(4, wallTop + 2, 0).Id).IsNotEqualTo(Blocks.Air);

        // And the one it does not: the face is left whole rather than opened at all.
        foreach (var along in new[] { 3, 4 })
            foreach (var course in new[] { 1, 2 })
                await Assert.That(large.GetBlock(along, wallTop + course, 0).Id).IsNotEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_gable_too_shallow_to_hold_the_window_is_left_whole()
    {
        // Asking for one on a hip, which leaves no gable anywhere, cuts nothing rather than cutting a hole in
        // the wall below where the gable would have been.
        var style = new HouseStyle
        {
            Wall = RoomPart.Of(new SolidMaterial(Blocks.Planks), 5),
            Roof = new RoofStyle
            {
                Form = RoofForm.Hip,
                Pitch = 1,
                GableWindows = new WindowStyle { Form = WindowForm.Pane, Block = Blocks.GlassPane, Width = 2, Height = 2, Sill = 1 },
            },
        };
        var world = House(11, 9, style);
        var wallTop = FloorY + 5;
        foreach (var edge in new[] { Side.North, Side.South, Side.West, Side.East })
            await Assert.That(Panes(world, edge, 11, 9, wallTop)).IsEqualTo(0);
    }

    /// <summary>How many panes stand in one face above the wall top — the gable's own courses.</summary>
    private static int Panes(VoxelWorld world, Side edge, int width, int depth, int wallTop)
    {
        var found = 0;
        for (var along = 0; along < (edge is Side.North or Side.South ? width : depth); along++)
            for (var y = wallTop + 1; y < wallTop + 12; y++)
            {
                var (x, z) = edge switch
                {
                    Side.North => (along, 0),
                    Side.South => (along, depth - 1),
                    Side.West => (0, along),
                    _ => (width - 1, along),
                };
                if (world.GetBlock(x, y, z).Id == Blocks.GlassPane) found++;
            }
        return found;
    }

    [Test]
    public async Task A_self_cut_door_keeps_a_block_of_wall_clear_of_both_posts()
    {
        // A door hard against the corner post reads as a hole knocked through the frame rather than a way in.
        var world = House(9, 7, new HouseStyle
        {
            Post = new SolidMaterial(Blocks.Log),
            Doorway = new Doorway { Width = 2 },
        });

        // The door is cut on a long side, so it runs along x. Its cells are air; the two beside the posts are
        // not.
        var open = Enumerable.Range(0, 9).Where(x => world.GetBlock(x, FloorY + 1, 0).Id == Blocks.Air).ToList();
        await Assert.That(open).IsNotEmpty();
        await Assert.That(open.Min()).IsGreaterThanOrEqualTo(2);
        await Assert.That(open.Max()).IsLessThanOrEqualTo(6);
    }

    [Test]
    public async Task A_face_too_narrow_for_a_two_wide_door_narrows_the_door_rather_than_the_margin()
    {
        // Five across leaves one cell once both margins are kept, so the opening narrows to it. The door is
        // what gives way, never the block of wall carrying the post — a narrow shed says it is narrow, and a
        // one-wide opening is a door.
        var world = House(5, 5, new HouseStyle { Doorway = new Doorway { Width = 2 } });
        var open = Enumerable.Range(0, 5).Where(x => world.GetBlock(x, FloorY + 1, 0).Id == OakDoorBlock).ToList();

        await Assert.That(open).IsEquivalentTo(new[] { 2 });
    }

    [Test]
    public async Task A_door_on_a_narrow_wall_still_clears_the_post()
    {
        // A two-wide door on a five-wide face at cells 2 and 3 would have cell 3 hard against the post at 4,
        // so it has to clear it.
        // Depth five so every width here is the long side and the house fronts on z — a house fronts on its
        // longer side, and a door on the other wall would simply not be at z = 0 to look for.
        foreach (var width in new[] { 5, 6, 7, 9, 11 })
        {
            var world = House(width, 5, new HouseStyle { Doorway = new Doorway { Width = 2 } });
            var open = Enumerable.Range(0, width)
                .Where(x => world.GetBlock(x, FloorY + 1, 0).Id is Blocks.Air or OakDoorBlock).ToList();

            await Assert.That(open).IsNotEmpty();
            await Assert.That(open.Min()).IsGreaterThanOrEqualTo(2);
            await Assert.That(open.Max()).IsLessThanOrEqualTo(width - 3);
        }
    }

    /// <summary>A frame's door is the entry contract and keeps the wall the frame chose — but a frame knows the
    /// room and not the building, so where the style stands a post the opening is still fitted clear of it. This
    /// is the path a library preview and a wool room take, and it was the one seating doors against the post.</summary>
    [Test]
    [Arguments(7)]
    [Arguments(9)]
    [Arguments(11)]
    public async Task A_handed_in_door_clears_the_post_a_frame_knew_nothing_about(int width)
    {
        var style = new HouseStyle { Post = new SolidMaterial(Blocks.Log), Doorway = new Doorway { Width = 2 } };
        var world = new VoxelWorld();
        // Hard against the corner cell, which is where a frame that never heard of a post would put it.
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, width, 7)), FloorY, style, doors: [new RoomDoor(Side.North, 1, 2)]);

        var open = Enumerable.Range(0, width)
            .Where(x => world.GetBlock(x, FloorY + 1, 0).Id == Blocks.Air).ToList();
        await Assert.That(open).IsNotEmpty();
        await Assert.That(open.Min()).IsGreaterThanOrEqualTo(2);
    }

    /// <summary>And a building with <b>no</b> post keeps the same margin, because the margin is not the post's.
    /// A corner is where two walls meet and turn, and an opening hard against that turn reads as a wall that
    /// failed rather than as a way through, in a plain shell exactly as in a framed house. Making it conditional
    /// would also mean one building gained and lost the margin as its corners were bound and unbound, which is a
    /// style deciding where a door goes.</summary>
    [Test]
    public async Task A_postless_shell_keeps_the_same_margin_as_a_framed_one()
    {
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 9, 7)), FloorY, new HouseStyle { Post = null },
            doors: [new RoomDoor(Side.North, 1, 2)]);

        var open = Enumerable.Range(0, 9)
            .Where(x => world.GetBlock(x, FloorY + 1, 0).Id == Blocks.Air).ToList();
        await Assert.That(open).IsNotEmpty();
        await Assert.That(open.Min()).IsGreaterThanOrEqualTo(2);
        await Assert.That(8 - open.Max()).IsGreaterThanOrEqualTo(2);
    }

    /// <summary>The margin a wool cage's own doors already keep is the one this rule asks for, so making it
    /// general costs them nothing. WX7 holds a door to at least one block narrower than the interior on each
    /// side, which is exactly the seat run — so a frame's door fits it without being narrowed, and only one
    /// pushed hard against a corner moves at all.</summary>
    [Test]
    [Arguments(6, 2)]
    [Arguments(8, 4)]
    [Arguments(9, 3)]
    [Arguments(10, 4)]
    public async Task A_frame_door_sized_by_WX7_is_never_narrowed_by_the_margin(int span, int doorWidth)
    {
        var world = new VoxelWorld();
        // Centred on the wall, which is where a frame puts a door it has room for.
        var lo = (span - doorWidth) / 2;
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, span, 7)), FloorY, new HouseStyle { Post = null },
            doors: [new RoomDoor(Side.North, lo, doorWidth)]);

        var open = Enumerable.Range(0, span)
            .Where(x => world.GetBlock(x, FloorY + 1, 0).Id == Blocks.Air).ToList();
        await Assert.That(open.Count).IsEqualTo(doorWidth);
        await Assert.That(open.Min()).IsEqualTo(lo);
    }

    /// <summary>A style may name the wall it fronts on, and it outranks the proportions. It is what lets a hall
    /// be entered at its gable end so the row of windows down its long walls survives — windows and doorways are
    /// both centred on a wall's run, and a seat a door meets is dropped rather than shifted.</summary>
    [Test]
    public async Task A_style_may_choose_the_wall_it_fronts_on()
    {
        var hall = new HouseStyle { Front = Side.West, Doorway = new Doorway { Width = 2 } };
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 21, 9)), FloorY, hall);

        // The long side is where the proportions would have put it, and it is whole.
        var longSide = Enumerable.Range(0, 21)
            .Where(x => world.GetBlock(x, FloorY + 1, 0).Id == Blocks.Air).ToList();
        await Assert.That(longSide).IsEmpty();

        // The gable end carries it instead.
        var end = Enumerable.Range(0, 9)
            .Where(z => world.GetBlock(0, FloorY + 1, z).Id == Blocks.Air).ToList();
        await Assert.That(end).IsNotEmpty();
    }

    // ── a house on more than one wing ───────────────────────────────────────────────────────────────

    /// <summary>An L: a hall along −z with a wing running north off its west end, and the fixture every pass
    /// <b>below the eave</b> is asked about — the sill, the posts, the wall runs, the notch and the floor. The
    /// wing is deeper than it is wide, so its ridge runs across the hall's and the two abut over the whole of
    /// the wing's end, which is what makes the pair a building at all
    /// (<see cref="WingJoints"/>). Nothing here asserts anything about the roof; the junction fixtures that do
    /// are <see cref="EllMarch"/> and <see cref="EllProject"/>.</summary>
    private static BuildingPlan Ell() => new([new Wing(ColumnRect.FromLast(0, 0, 10, 6)), new Wing(ColumnRect.FromLast(0, 7, 5, 13))]);

    /// <summary>Everything below the eave follows the plan rather than the box drawn round it. The notch is the
    /// cell that tells them apart: a pass reading a min and a max writes into it, and the building never stood
    /// there.</summary>
    [Test]
    public async Task A_house_on_two_wings_builds_nothing_in_the_notch()
    {
        var plan = Ell();
        var world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, new HouseStyle
        {
            Doorway = new Doorway
            {
                Door = DoorMaterial.StainedGlass,
            },
        });

        // Deep in the notch, clear of the block of sill that legitimately rings the building.
        foreach (var (x, z) in new[] { (9, 11), (10, 12), (8, 12) })
        {
            await Assert.That(plan.Cells.Contains((x, z))).IsFalse();
            await Assert.That(plan.Around.Contains((x, z))).IsFalse();
            for (var y = FloorY - 2; y <= FloorY + 2; y++)
                await Assert.That(world.GetBlock(x, y, z).Id).IsEqualTo(Blocks.Air);
        }

        // The floor is laid over every cell the plan does hold, the crook of the two wings included.
        foreach (var (x, z) in plan.Cells)
            await Assert.That(world.GetBlock(x, FloorY, z).Id).IsNotEqualTo(Blocks.Air);
    }

    /// <summary>The sill runs one block proud of the outline, so it follows the plan into the crook instead of
    /// squaring the building off. It is the pass a bounding box gets most visibly wrong.</summary>
    [Test]
    public async Task The_sill_rings_the_outline_rather_than_the_box()
    {
        var plan = Ell();
        var world = new VoxelWorld();
        // A footing is stated rather than inherited: no footing is the default, and a building without one
        // has no sill for this to be about.
        LaidHouse.Into(world, plan, FloorY, new HouseStyle
        {
            Foundation = new Foundation
            {
                Plate = RoomPart.Of(new SolidMaterial(Blocks.Planks), 2),
                Footing = new SolidMaterial(Blocks.Cobblestone),
            },
        });

        var sill = new HashSet<Column>();
        for (var x = plan.Bounds.MinX - 2; x <= plan.Bounds.LastX + 2; x++)
            for (var z = plan.Bounds.MinZ - 2; z <= plan.Bounds.LastZ + 2; z++)
                if (!plan.Cells.Contains((x, z)) && world.GetBlock(x, FloorY, z).Id != Blocks.Air) sill.Add((x, z));

        await Assert.That(Columns.Of(sill.Select(at => (Column)at))).IsEqualTo(plan.Around);
    }

    /// <summary>The shell closes on more than one wing too. A roof drawn per plan cell is easy to leave gaps in,
    /// and the walls of a plan that turns a corner are the pass most likely to leave one.</summary>
    [Test]
    public async Task A_house_on_two_wings_is_sealed()
    {
        var plan = Ell();
        var world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, new HouseStyle
        {
            Doorway = new Doorway
            {
                Door = DoorMaterial.StainedGlass,
            },
        });

        // Started in the crook, which is the cell furthest from any one wing's own walls.
        var start = (4, FloorY + 1, 5);
        var seen = new HashSet<BlockPlace> { start };
        var queue = new Queue<BlockPlace>([start]);
        var escaped = false;
        while (queue.Count > 0 && !escaped)
        {
            var (x, y, z) = queue.Dequeue();
            if (x < plan.Bounds.MinX - 4 || x > plan.Bounds.LastX + 4 || z < plan.Bounds.MinZ - 4 || z > plan.Bounds.LastZ + 4
                || y > FloorY + 30) { escaped = true; break; }
            foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
            {
                var next = (x + dx, y + dy, z + dz);
                if (world.GetBlock(next.Item1, next.Item2, next.Item3).Id != Blocks.Air) continue;
                if (seen.Add(next)) queue.Enqueue(next);
            }
        }
        await Assert.That(escaped).IsFalse();
    }

    /// <summary>Six posts on an L, not five: the cell where two wings meet is a corner the walls run into, and
    /// it takes a post exactly as the five the building turns away at do.</summary>
    [Test]
    public async Task An_ell_stands_on_six_posts()
    {
        var plan = Ell();
        var world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, new HouseStyle());

        var posts = plan.Cells
            .Where(cell => world.GetBlock(cell.X, FloorY + 3, cell.Z).Id == Blocks.Log).ToList();
        await Assert.That(posts.Count).IsEqualTo(6);
        await Assert.That(posts).Contains((X: 5, Z: 6));      // the turn, where the two wings meet
    }

    /// <summary>The building is closed <b>diagonally</b> as well as squarely, which is a different question from
    /// whether air escapes it.
    ///
    /// <para>Where two wings meet, the two walls running into the turn touch along a single vertical edge and
    /// nothing else. Leave the cell behind that edge open and the building has no block where it turns and the
    /// room shows through the seam — and a flood fill walks past it without a word, because nothing can step
    /// diagonally. So the question is asked of the geometry instead: no cell inside the house may touch the
    /// outside at all, corners included.</para></summary>
    [Test]
    public async Task No_room_touches_the_outside_across_a_diagonal()
    {
        var plan = Ell();
        var world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, new HouseStyle
        {
            Doorway = new Doorway
            {
                Door = DoorMaterial.StainedGlass,
            },
        });

        var course = FloorY + 3;
        foreach (var (x, z) in plan.Cells)
        {
            if (world.GetBlock(x, course, z).Id != Blocks.Air) continue;      // a wall or a post, not a room
            for (var dx = -1; dx <= 1; dx++)
                for (var dz = -1; dz <= 1; dz++)
                    if (!plan.Cells.Contains((x + dx, z + dz)))
                        await Assert.That(world.GetBlock(x + dx, course, z + dz).Id)
                            .IsNotEqualTo(Blocks.Air);
        }
    }

    /// <summary>A plan with no cell off its own wall has no room in it, whatever shape it is — the refusal a
    /// span under three blocks gets.</summary>
    [Test]
    public async Task A_plan_with_no_inside_is_refused()
    {
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromLast(0, 0, 9, 1)), FloorY, new HouseStyle());
        await Assert.That(world.GetBlock(0, FloorY, 0).Id).IsEqualTo(Blocks.Air);
    }

    /// <summary>A wing may stop below the one beside it, and the storey above then walls itself along the line
    /// they shared. Downstairs the two are one room and that line carries no wall; upstairs it is the taller
    /// wing's own outline, so the wall is built by the ordinary storey pass rather than by a rule about
    /// neighbours.</summary>
    [Test]
    public async Task A_storey_above_a_stopped_wing_walls_the_line_they_shared()
    {
        var plan = new BuildingPlan([new Wing(ColumnRect.FromLast(0, 0, 10, 6), new WingSpec(StoreysHigh: 2)), new Wing(ColumnRect.FromLast(0, 7, 6, 12), new WingSpec(StoreysHigh: 1))]);
        var style = new HouseStyle
        {
            Storeys = [new Storey { Clear = 4 }, new Storey { Clear = 4 }],
            Doorway = new Doorway { Door = DoorMaterial.StainedGlass },
        };
        var world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, style);

        // The shared line, clear of the corners at either end of it.
        foreach (var x in new[] { 2, 3, 4 })
        {
            await Assert.That(world.GetBlock(x, FloorY + 2, 6).Id).IsEqualTo(Blocks.Air);      // one room below
            await Assert.That(world.GetBlock(x, FloorY + 8, 6).Id).IsNotEqualTo(Blocks.Air);   // walled above
        }

        // And the wing itself carries no upper storey: no floor was laid over it for a room nobody built.
        await Assert.That(world.GetBlock(3, FloorY + 5, 10).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(3, FloorY + 5, 3).Id).IsNotEqualTo(Blocks.Air);       // the hall's slab
    }

    // ── the roof over more than one wing ────────────────────────────────────────────────────────────

    /// <summary>A T: a hall along −z with a cross wing running north out of the middle of it. The wing is
    /// narrower than it is deep, so its ridge runs the other way from the hall's — which is what puts one of
    /// its gable ends against the hall and the other out in the open. The two <b>abut</b>: the wing's last row
    /// is the one before the hall's first, which is the whole of how a junction is drawn.</summary>
    private static BuildingPlan Tee() => new([new Wing(ColumnRect.FromLast(0, 6, 9, 10)), new Wing(ColumnRect.FromLast(2, 0, 6, 5))]);

    /// <summary>An L on the same hall, with the wing set against its corner rather than its middle. Its ridge
    /// runs across the hall's, which is what makes the meeting a junction at all — see <see cref="Ell"/>, whose
    /// two ridges are parallel and which therefore exercises none of this.</summary>
    private static BuildingPlan EllMarch() => new([new Wing(ColumnRect.FromLast(0, 6, 9, 10)), new Wing(ColumnRect.FromLast(0, 0, 4, 5))]);

    /// <summary>The same L, and the same two rectangles, with the wing asking to carry its roof across the hall
    /// instead of stopping in it — so its second gable stands in the open on the far side. <b>Nothing about the
    /// plan differs</b>: a projection is the one thing about a junction the rectangles cannot say, which is why
    /// the wing says it.</summary>
    private static BuildingPlan EllProject() =>
        new([new Wing(ColumnRect.FromLast(0, 6, 9, 10)), new Wing(ColumnRect.FromLast(0, 0, 4, 5), new WingSpec(Projects: true))]);

    /// <summary>
    /// <b>A wing's end that stands against its neighbour is not a gable.</b> It is a doorway between two halves
    /// of one building — open at the storey, and open above it. Filled anyway it walls the wing's attic off
    /// from the hall's, so a building that reads as one shape from outside comes out with two sealed lofts in
    /// it. A marching T therefore carries <b>three</b> gable faces and a projecting one carries four, which is
    /// the difference between the two junctions stated as something countable.
    ///
    /// <para>An earlier form of this test asserted the opposite — that the two ends are the same gable — and
    /// passed while the attic was in two pieces. The end against the hall is the one thing about a wing that
    /// its open end cannot stand in for.</para>
    /// </summary>
    [Test]
    public async Task A_wings_end_against_its_neighbour_carries_no_gable()
    {
        // The gable takes a material of its own, because the default style walls and roofs in the same block
        // and a face cannot be told from a slope that is made of the same thing.
        var style = new HouseStyle
        {
            Roof = new RoofStyle { Form = RoofForm.Gable, Pitch = 1, Gable = new SolidMaterial(Blocks.EndStone) },
        };
        var world = Built(Tee(), style);
        var wing = Tee().Wings[1];

        var open = 0;
        for (var x = wing.Rect.MinX; x <= wing.Rect.LastX; x++)
            for (var y = FloorY + style.WallCourses + 1; y <= FloorY + 24; y++)
            {
                // MaxZ is the end standing on the hall's wall; MinZ is the end out in the open.
                if (world.GetBlock(x, y, wing.Rect.MinZ).Id == Blocks.EndStone) open++;
                var against = world.GetBlock(x, y, wing.Rect.LastZ).Id;
                await Assert.That((x, y, against)).IsNotEqualTo((x, y, Blocks.EndStone));
            }

        // The open end does carry one, or the comparison above is measuring nothing.
        await Assert.That(open).IsGreaterThan(0);
    }

    /// <summary>
    /// <b>The attic over a junction is one space.</b> Above the eave only walls and gable faces rise, and the
    /// roof at each course closes a single outline with them — so every course that has an attic at all has
    /// exactly <b>one</b> pocket of air inside it. Two wings of one building share their loft; they do not each
    /// get their own.
    ///
    /// <para>Counted by flood fill from outside the plan, which is the only reading that cannot be satisfied by
    /// a roof with a hole in its body: a seal test passes on one, and this does not.</para>
    /// </summary>
    [Test]
    [MethodDataSource(nameof(Junctions))]
    public async Task An_attic_over_a_junction_is_one_space(string name, BuildingPlan plan)
    {
        var style = new HouseStyle();
        var world = Built(plan, style);
        const int lo = -4, hi = 16;

        var attics = 0;
        for (var y = FloorY + style.WallCourses + 1; y <= FloorY + 24; y++)
        {
            bool Solid(int x, int z) => world.GetBlock(x, y, z).Id != Blocks.Air;
            var seen = new HashSet<Column>();
            var outside = new Queue<Column>();
            for (var x = lo; x <= hi; x++) { outside.Enqueue((x, lo)); outside.Enqueue((x, hi)); }
            for (var z = lo; z <= hi; z++) { outside.Enqueue((lo, z)); outside.Enqueue((hi, z)); }
            while (outside.Count > 0)
            {
                var (x, z) = outside.Dequeue();
                if (x < lo || x > hi || z < lo || z > hi || Solid(x, z) || !seen.Add((x, z))) continue;
                outside.Enqueue((x + 1, z)); outside.Enqueue((x - 1, z));
                outside.Enqueue((x, z + 1)); outside.Enqueue((x, z - 1));
            }

            var pockets = 0;
            var counted = new HashSet<Column>();
            for (var x = lo; x <= hi; x++)
                for (var z = lo; z <= hi; z++)
                {
                    if (Solid(x, z) || seen.Contains((x, z)) || counted.Contains((x, z))) continue;
                    pockets++;
                    var fill = new Queue<Column>();
                    fill.Enqueue((x, z));
                    while (fill.Count > 0)
                    {
                        var (a, b) = fill.Dequeue();
                        if (a < lo || a > hi || b < lo || b > hi || Solid(a, b) || !counted.Add((a, b))) continue;
                        fill.Enqueue((a + 1, b)); fill.Enqueue((a - 1, b));
                        fill.Enqueue((a, b + 1)); fill.Enqueue((a, b - 1));
                    }
                }

            await Assert.That((name, y, pockets)).IsEqualTo((name, y, pockets == 0 ? 0 : 1));
            if (pockets == 1) attics++;
        }

        // A building with no enclosed course at all would satisfy the loop and mean nothing.
        await Assert.That(attics).IsGreaterThan(0);
    }

    /// <summary>A 5 × 5 wing on the same hall, crossing only because it says so. Left to its proportions it
    /// ties and takes the along-x ridge, which is the hall's, and the two roofs meet in a gutter. It shares the
    /// hall's near row exactly as the other junction fixtures do — a wing that merely abuts one has no ground in
    /// common with it to open through.</summary>
    private static BuildingPlan EllSquare() =>
        new([new Wing(ColumnRect.FromLast(0, 6, 9, 10)), new Wing(ColumnRect.FromLast(0, 1, 4, 5), new WingSpec(Ridge: RidgeAxis.AlongZ))]);

    public static IEnumerable<(string, BuildingPlan)> Junctions() =>
    [
        ("T marched", Tee()), ("T projected", Crossed()),
        ("L marched", EllMarch()), ("L projected", EllProject()),
        ("L squared, ridge stated", EllSquare()),
    ];

    /// <summary>
    /// <b>A wing may state which way its ridge runs, because its own proportions cannot know whether it
    /// crosses anything.</b> Whether two wings make a junction at all is whether their ridges cross, and read
    /// from each wing alone they easily do not — a 10 × 5 hall and a 7 × 6 wing are both wider than deep, so
    /// both ridges run along x and the roofs meet in a gutter rather than a valley. A <b>square</b> wing is the
    /// sharper case: it has no longer side at all, the comparison ties, and it can therefore never cross
    /// anything whatever an author wanted. Stated, it crosses — and the same 5 × 5 then answers every law a
    /// junction is held to, which is what <see cref="Junctions"/> puts it through.
    /// </summary>
    [Test]
    public async Task A_square_wing_cannot_cross_by_its_proportions_and_may_say_so()
    {
        var square = new Wing(ColumnRect.FromLast(0, 1, 4, 5));
        await Assert.That(square.RidgeAlongX).IsTrue();                       // 4 <= 4 — the tie
        await Assert.That(square.GableEnds).IsEquivalentTo([Side.West, Side.East]);             // its ±x walls

        var stated = square with { Spec = square.Spec with { Ridge = RidgeAxis.AlongZ } };
        await Assert.That(stated.RidgeAlongX).IsFalse();
        await Assert.That(stated.GableEnds).IsEquivalentTo([Side.North, Side.South]);             // now its ±z walls

        // The hall it stands against is wider than it is deep, so it keeps the along-x ridge either way, and
        // the two cross only because the wing said which way it runs.
        await Assert.That(new Wing(ColumnRect.FromLast(0, 6, 9, 10)).RidgeAlongX).IsTrue();

        // A stated axis is what the roof is actually built on, not merely what the wing reports.
        var style = new HouseStyle();
        var world = Built(EllSquare(), style);
        var ridge = FloorY + style.WallCourses + 3;
        var alongZ = 0;
        for (var z = 1; z <= 5; z++) if (world.GetBlock(2, ridge, z).Id != Blocks.Air) alongZ++;
        var alongX = 0;
        for (var x = 0; x <= 4; x++) if (world.GetBlock(x, ridge, 3).Id != Blocks.Air) alongX++;
        await Assert.That(alongZ).IsGreaterThan(alongX);
    }

    /// <summary>
    /// <b>A verge is the outer rim of a roof, and a march is the roof carrying on rather than stopping.</b> A
    /// march's first step lands exactly on the wing's own overhang line, so a rim asked of the wing's own
    /// rectangle stamps verge in the middle of the roof it has just run into. Counted at the ridge course,
    /// where a gable's verge is one cell per end that stands in the open: <b>three</b> on a marching T and
    /// four on a projecting one.
    /// </summary>
    [Test]
    [Arguments("T marched", 3)]
    [Arguments("T projected", 4)]
    [Arguments("L marched", 3)]
    [Arguments("L projected", 4)]
    [Arguments("L squared, ridge stated", 3)]
    public async Task Verge_at_the_ridge_course_counts_the_ends_that_stand_open(string name, int ends)
    {
        var style = new HouseStyle();
        var plan = Junctions().Single(pair => pair.Item1 == name).Item2;
        var world = Built(plan, style);
        var verge = (SolidMaterial)style.Roof.Verge;

        var ridge = FloorY + style.WallCourses + 3;
        var found = new List<Column>();
        for (var x = -4; x <= 16; x++)
            for (var z = -4; z <= 16; z++)
            {
                var (id, data) = world.GetBlock(x, ridge, z);
                if (id == verge.Id && data == verge.Data) found.Add((x, z));
            }

        await Assert.That((name, found.Count)).IsEqualTo((name, ends));
    }

    /// <summary>
    /// <b>An eave never fills the triangle a verge hangs open.</b> A verge climbs, so the cells under it are
    /// air; an eave does not, so its overhang is one solid course running the length. Where a wing's eave
    /// overhang reaches the column another wing's gable oversails, the verge stands higher and the eave gives
    /// way — an eave under a verge has no slope above it to catch anything from.
    ///
    /// <para>Read against the hall stamped <b>alone</b>, which is the only oracle that does not beg the
    /// question of how high its own gable stands there.</para>
    /// </summary>
    [Test]
    public async Task An_eave_overhang_leaves_a_neighbours_verge_triangle_open()
    {
        var style = new HouseStyle();
        var world = Built(EllProject(), style);

        var lone = new VoxelWorld();
        LaidHouse.Into(lone, new BuildingPlan(ColumnRect.FromLast(0, 6, 9, 10)), FloorY, style);

        var checkedCells = 0;
        for (var z = 6; z <= 10; z++)
        {
            var crown = FloorY - 1;
            for (var y = FloorY + 24; y >= FloorY; y--)
                if (lone.GetBlock(-1, y, z).Id != Blocks.Air) { crown = y; break; }
            await Assert.That((z, crown)).IsEqualTo((z, crown));

            for (var y = FloorY + style.WallCourses; y < crown; y++)
            {
                await Assert.That((z, y, world.GetBlock(-1, y, z).Id)).IsEqualTo((z, y, Blocks.Air));
                checkedCells++;
            }
        }

        // The hall's gable has to actually oversail this column, or nothing above was asserted.
        await Assert.That(checkedCells).IsGreaterThan(0);
    }

    // ── a junction of two unequal wings ─────────────────────────────────────────────────────────────

    /// <summary>A hall of two storeys with a one-storey cross wing running out of the middle of its far side:
    /// the hall's ridge lies <b>along</b> the edge they share and the wing's runs <b>into</b> it, so the wing
    /// marches, and the wing stands far enough below that the hall's eave overhangs its roof rather than
    /// meeting it.</summary>
    private static BuildingPlan LowWing() =>
        new([new Wing(ColumnRect.FromLast(0, 0, 12, 9), new WingSpec(StoreysHigh: 2)),
             new Wing(ColumnRect.FromLast(3, 10, 9, 16), new WingSpec(StoreysHigh: 1, Ridge: RidgeAxis.AlongZ))]);

    private static HouseStyle TwoStorey(RoofStyle roof) => new()
    {
        Storeys = [new Storey { Clear = 4 }, new Storey { Clear = 4 }],
        Roof = roof,
    };

    /// <summary>
    /// <b>A roof over its own walls is the cover on its own rooms, and a neighbour's eave may not hollow it
    /// out.</b> The row where a lower wing meets a taller one falls under that wing's overhang, which crowns
    /// several courses above it — and a roof that gives way to whatever crowns higher gives way there, all the
    /// way across, leaving the wing's gable standing open under an eave.
    ///
    /// <para>Read against the wing stamped <b>alone</b>, on its own stated ridge, which is the only oracle
    /// for where its own roof belongs that does not ask the junction what it did.</para>
    /// </summary>
    [Test]
    public async Task A_lower_wings_roof_covers_its_own_walls_under_the_halls_eave()
    {
        var roof = new RoofStyle { Form = RoofForm.Gable, Pitch = 2, Overhang = 1 };
        var world = Built(LowWing(), TwoStorey(roof));

        var lone = new VoxelWorld();
        LaidHouse.Into(lone, new BuildingPlan([new Wing(ColumnRect.FromLast(3, 10, 9, 16), new WingSpec(Ridge: RidgeAxis.AlongZ))]),
                           FloorY, new HouseStyle { Storeys = [new Storey { Clear = 4 }], Roof = roof });

        var covered = 0;
        for (var x = 3; x <= 9; x++)
        {
            var crown = FloorY - 1;
            for (var y = FloorY + 24; y >= FloorY; y--)
                if (lone.GetBlock(x, y, 10).Id != Blocks.Air) { crown = y; break; }
            await Assert.That((x, world.GetBlock(x, crown, 10).Id)).IsNotEqualTo((x, Blocks.Air));
            covered++;
        }

        await Assert.That(covered).IsEqualTo(7);
    }

    /// <summary>
    /// <b>An edge is a question about height, not about plan.</b> Two wings of one building share an outline
    /// and not a surface, so a taller wing's roof looking out over a lower one has a neighbour inside the
    /// building's outline and a drop beside it all the same — and the trim belongs on that edge as much as it
    /// does over open ground.
    ///
    /// <para>Flat lids with no overhang, so the two plans do not touch and nothing turns on which roof is
    /// showing: the edge is the whole of what is asked.</para>
    /// </summary>
    [Test]
    public async Task A_taller_wings_roof_is_trimmed_where_it_looks_out_over_a_lower_one()
    {
        var style = TwoStorey(new RoofStyle { Form = RoofForm.Flat, Overhang = 0 });
        var plan = new BuildingPlan([new Wing(ColumnRect.FromLast(0, 0, 9, 9), new WingSpec(StoreysHigh: 2)),
                                     new Wing(ColumnRect.FromLast(10, 2, 15, 7), new WingSpec(StoreysHigh: 1))]);
        var world = Built(plan, style);
        var verge = (SolidMaterial)style.Roof.Verge;
        var body = (SolidMaterial)style.Roof.Body;

        var crown = FloorY - 1;
        for (var y = FloorY + 24; y >= FloorY; y--)
            if (world.GetBlock(0, y, 0).Id != Blocks.Air) { crown = y; break; }

        // The hall's own lid is body in the middle and trimmed all the way round, the side the wing abuts
        // included — that side stands five courses over the wing's lid and is as much an edge as any other.
        await Assert.That(world.GetBlock(4, crown, 4)).IsEqualTo((body.Id, body.Data));
        for (var z = 2; z <= 7; z++)
            await Assert.That((z, world.GetBlock(9, crown, z))).IsEqualTo((z, (verge.Id, verge.Data)));
    }

    /// <summary>A gable window is cut into a gable, so it is held to the same outline the gable itself rises
    /// on: the <b>body's</b> perimeter. The side a wing stands against its neighbour on is a doorway between
    /// two halves of one building rather than an outside face, and a window centred there has no gable to cut
    /// — it is a pane hanging in the air between two roofs.</summary>
    [Test]
    public async Task A_gable_window_is_cut_only_into_a_face_the_building_is_outside()
    {
        var style = TwoStorey(new RoofStyle
        {
            Form = RoofForm.Gable, Pitch = 2, Overhang = 1,
            Gable = new SolidMaterial(Blocks.HardenedClay, 0),
            GableWindows = new WindowStyle { Form = WindowForm.Pane, Sill = 1, Width = 1, Height = 1 },
        });
        var world = Built(LowWing(), style);
        var pane = style.Roof.GableWindows.Block;

        var open = 0;
        for (var x = 3; x <= 9; x++)
            for (var y = FloorY; y <= FloorY + 24; y++)
            {
                // z 10 is the wing's end against the hall: inside the building, and no face at all.
                await Assert.That((x, y, world.GetBlock(x, y, 10).Id)).IsNotEqualTo((x, y, pane));
                if (world.GetBlock(x, y, 16).Id == pane) open++;
            }

        // And its other end stands in the open, where a gable window is exactly what belongs.
        await Assert.That(open).IsGreaterThan(0);
    }

    /// <summary>The T's wing carrying its roof across the hall, so the cell past its second gable end is
    /// outside every wing and that end stands in the open — which is the only way a wing gets a second gable.
    /// The roof reaches the hall's far wall or it does not project at all: a gable landing mid-slope is a shape
    /// the stamper never builds, because the extension is taken to that wall rather than to a distance.</summary>
    private static BuildingPlan Crossed() =>
        new([new Wing(ColumnRect.FromLast(0, 6, 9, 10)), new Wing(ColumnRect.FromLast(2, 0, 6, 5), new WingSpec(Projects: true))]);

    /// <summary>
    /// <b>A wing's two gable ends carry the same triangle.</b> A wing drawn
    /// through its neighbour ends on that neighbour's far wall, and its gable there — face, slope and verge —
    /// is the gable that closes the building's other end, mirrored.
    ///
    /// <para><b>Below the eave they differ, and should.</b> The wing's own end is a corner the building turns
    /// away at and stands on posts; the end on the neighbour's wall is a stretch of that wall, and the building
    /// turns at the neighbour's corners instead — several blocks further along. What has to match is the
    /// <b>triangle</b>, and it does; no post is added where a wall runs straight on, because that would not be
    /// a corner. The difference below the line is asserted rather than trimmed out, so that the day it moves,
    /// something says so.</para>
    /// </summary>
    [Test]
    public async Task A_wings_two_gable_ends_carry_the_same_triangle()
    {
        var plan = Crossed();
        var wing = plan.Wings[1];
        // A projecting wing's far gable stands on the hall's far wall, which its own rectangle stops well
        // short of: the roof is what carries across, and the wall it arrives on is the hall's.
        var farWall = plan.Wings[0].Rect.LastZ;
        var style = new HouseStyle { Roof = new RoofStyle { Form = RoofForm.Gable, Pitch = 1 } };
        var world = Built(plan, style);
        var eave = FloorY + style.WallCourses;

        var seen = 0;
        for (var x = wing.Rect.MinX; x <= wing.Rect.LastX; x++)
            for (var y = eave + 1; y <= FloorY + 24; y++)
            {
                var through = world.GetBlock(x, y, farWall);        // the end on the hall's far wall
                var open = world.GetBlock(x, y, wing.Rect.MinZ);         // the end that closes the building
                await Assert.That((x, y, through.Id, through.Data)).IsEqualTo((x, y, open.Id, open.Data));
                if (through.Id != Blocks.Air) seen++;
            }
        await Assert.That(seen).IsGreaterThan(0);

        // And below it they part exactly where the building's own corners are, which is the corner columns.
        var turns = Enumerable.Range(wing.Rect.MinX, wing.Rect.Width)
            .Where(x => world.GetBlock(x, eave, wing.Rect.MinZ) != world.GetBlock(x, eave, farWall))
            .ToList();
        await Assert.That(turns).IsEquivalentTo(new[] { wing.Rect.MinX, wing.Rect.LastX });
    }

    /// <summary>
    /// <b>A wing that marches makes a T; one that projects makes a +.</b> It is the same rule either way and
    /// never a mode: where two ridges cross the higher one stands. A marching wing carries its ridge into the
    /// hall only as far as the hall's own ridge and stops there — nothing penetrates — so the tallest course
    /// reads as a T. The same two rectangles with the wing projecting carry its ridge the whole way to the
    /// hall's far wall, and the two cross, which reads as a +.
    /// </summary>
    [Test]
    public async Task A_wing_stopping_short_makes_a_T_and_one_drawn_through_makes_a_plus()
    {
        var style = new HouseStyle { Roof = new RoofStyle { Form = RoofForm.Gable, Pitch = 1 } };
        var eave = FloorY + style.WallCourses;

        int Surface(BuildingPlan plan, int x, int z)
        {
            var world = Built(plan, style);
            for (var y = FloorY + 20; y >= eave; y--)
                if (world.GetBlock(x, y, z).Id != Blocks.Air) return y - eave;
            return -1;
        }

        // The hall's ridge sits at z=8 and the wing's at x=4, both three courses over the eave.
        const int hallRidge = 8, wingRidge = 4, top = 3;

        // Stopped short: the wing's ridge reaches the hall's and goes no further.
        await Assert.That(Surface(Tee(), wingRidge, hallRidge)).IsEqualTo(top);
        await Assert.That(Surface(Tee(), wingRidge, hallRidge + 1)).IsEqualTo(top - 1);

        // Projecting: it carries on past, and out over the hall's own overhang.
        await Assert.That(Surface(Crossed(), wingRidge, hallRidge + 1)).IsEqualTo(top);
        await Assert.That(Surface(Crossed(), wingRidge, hallRidge + 3)).IsEqualTo(top);

        // Either way the hall's own ridge survives the crossing whole.
        foreach (var plan in new[] { Tee(), Crossed() })
            for (var x = 0; x <= 9; x++)
                await Assert.That(Surface(plan, x, hallRidge)).IsEqualTo(top);
    }

    /// <summary>
    /// <b>A march that can never be struck still stops.</b> The wing's ridge marches on the hall's wall exactly
    /// as <see cref="A_wing_stopping_short_makes_a_T_and_one_drawn_through_makes_a_plus"/> does, but this wing's
    /// own pitch is steeper than the hall's — so its ridge stands taller than the hall's ever gets, and nothing
    /// in the hall's own roof is ever tall enough for the march to hit. Left unbounded that runs the march the
    /// whole length of the hall and out its far overhang, the drawn-through shape of a wing whose footprint was
    /// never drawn that far. Bounded by the wing's own distance from its own eave instead, the march reaches a
    /// few courses in and stops there — short of the hall's far wall, whatever the hall's own roof is doing.
    /// </summary>
    [Test]
    public async Task A_steeper_wings_march_stops_short_of_a_shallower_halls_far_wall()
    {
        var plan = new BuildingPlan([
            new Wing(ColumnRect.FromLast(0, 5, 9, 9), new WingSpec(Form: RoofForm.Gable, Pitch: 1)),
            new Wing(ColumnRect.FromLast(2, 0, 6, 5), new WingSpec(Form: RoofForm.Gable, Pitch: 2)),
        ]);
        var style = new HouseStyle();
        var world = Built(plan, style);

        // The hall exactly as it would have stood with no wing at all, to read what its own roof does on its
        // own — the only oracle that does not beg the question of what the march ought to leave behind.
        var lone = new VoxelWorld();
        LaidHouse.Into(lone, new BuildingPlan(ColumnRect.FromLast(0, 5, 9, 9)), FloorY, style);

        var wing = plan.Wings[1];
        var untouched = 0;
        for (var x = wing.Rect.MinX; x <= wing.Rect.LastX; x++)
        {
            // A course this many blocks from its own wall is the furthest the march may ever reach for it.
            var reachable = Math.Min(x - wing.Rect.MinX, wing.Rect.LastX - x);
            for (var z = wing.Rect.LastZ + reachable + 1; z <= 12; z++)
                for (var y = FloorY; y <= FloorY + 20; y++)
                {
                    var marched = world.GetBlock(x, y, z);
                    var alone = lone.GetBlock(x, y, z);
                    await Assert.That((marched.Id, marched.Data)).IsEqualTo((alone.Id, alone.Data));
                    if (alone.Id != Blocks.Air) untouched++;
                }
        }
        // The bound has to actually be crossed somewhere, or the comparison holds vacuously.
        await Assert.That(untouched).IsGreaterThan(0);
    }

    /// <summary>
    /// <b>The same stop, where the hall has no ridge to strike at all.</b> A flat lid never rises, so a probe
    /// waiting to be "hit" by the hall's own roof waits forever: every course of the wing's gable is eventually
    /// taller than the flat lid's one constant course, and a march without a bound would run every one of them the length of
    /// the hall. The distance bound does not care that the hall is flat — it never asked the hall anything.
    /// </summary>
    [Test]
    public async Task A_march_against_a_flat_roofed_hall_stops_without_a_ridge_to_strike()
    {
        var plan = new BuildingPlan([
            new Wing(ColumnRect.FromLast(0, 5, 9, 9), new WingSpec(Form: RoofForm.Flat)),
            new Wing(ColumnRect.FromLast(2, 0, 6, 5), new WingSpec(Form: RoofForm.Gable, Pitch: 1)),
        ]);
        var style = new HouseStyle();
        var world = Built(plan, style);

        var lone = new VoxelWorld();
        LaidHouse.Into(lone, new BuildingPlan(ColumnRect.FromLast(0, 5, 9, 9)), FloorY, style with { Roof = style.Roof with { Form = RoofForm.Flat } });

        var wing = plan.Wings[1];
        var untouched = 0;
        for (var x = wing.Rect.MinX; x <= wing.Rect.LastX; x++)
        {
            var reachable = Math.Min(x - wing.Rect.MinX, wing.Rect.LastX - x);
            for (var z = wing.Rect.LastZ + reachable + 1; z <= 12; z++)
                for (var y = FloorY; y <= FloorY + 20; y++)
                {
                    var marched = world.GetBlock(x, y, z);
                    var alone = lone.GetBlock(x, y, z);
                    await Assert.That((marched.Id, marched.Data)).IsEqualTo((alone.Id, alone.Data));
                    if (alone.Id != Blocks.Air) untouched++;
                }
        }
        await Assert.That(untouched).IsGreaterThan(0);
    }

    private static VoxelWorld Built(BuildingPlan plan, HouseStyle style)
    {
        var world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, style);
        return world;
    }

    /// <summary>Every cell the plan stands on is roofed. The cut is what makes this worth asking: it takes the
    /// roof a projecting wing pushes into out of the way, and taken one column too wide it opens a hole nothing
    /// fills — the verge that was to sit there is itself standing over the hall's wall, so the rule that keeps
    /// roof out from under a wall keeps it out too, and the building is left open to the sky down both sides of
    /// the wing. A flood fill from inside finds it; a plan of the highest block over each column shows it at a
    /// glance, which is how it was found.</summary>
    [Test]
    public async Task A_cross_gable_leaves_no_hole_where_it_cut()
    {
        var plan = Crossed();
        var style = new HouseStyle { Roof = new RoofStyle { Form = RoofForm.Gable, Pitch = 1 } };
        var world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, style);

        var eave = FloorY + style.WallCourses;
        foreach (var (x, z) in plan.Cells)
        {
            var roofed = Enumerable.Range(eave, 20).Any(y => world.GetBlock(x, y, z).Id != Blocks.Air);
            await Assert.That(roofed).IsTrue();
        }
    }

    /// <summary>A roof reaches its own walls and its own overhang, and stops. A wing may not hang a stub of
    /// itself over ground no wall of the building stands on.</summary>
    [Test]
    public async Task No_roof_stands_further_out_than_a_wings_own_overhang()
    {
        var plan = Tee();
        var style = new HouseStyle { Roof = new RoofStyle { Form = RoofForm.Gable, Pitch = 1 } };
        var world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, style);

        var reach = Math.Max(0, style.Roof.Overhang);
        for (var x = plan.Bounds.MinX - 4; x <= plan.Bounds.LastX + 4; x++)
            for (var z = plan.Bounds.MinZ - 4; z <= plan.Bounds.LastZ + 4; z++)
            {
                if (plan.Wings.Any(wing => wing.Rect.Grown(reach).Contains((x, z)))) continue;
                for (var y = FloorY; y <= FloorY + 24; y++)
                    await Assert.That(world.GetBlock(x, y, z).Id).IsEqualTo(Blocks.Air);
            }
    }

    /// <summary>No roof block below the wall top of whatever covers that cell — under a wall is inside the
    /// building. It is what makes a wing that stops lower stop <em>against</em> its taller neighbour instead of
    /// pushing a slope through its standing wall.</summary>
    [Test]
    public async Task A_shorter_wings_roof_stops_against_its_taller_neighbour()
    {
        var plan = new BuildingPlan([new Wing(ColumnRect.FromLast(0, 0, 10, 6), new WingSpec(StoreysHigh: 2)), new Wing(ColumnRect.FromLast(0, 7, 6, 12), new WingSpec(StoreysHigh: 1))]);
        var style = new HouseStyle
        {
            Storeys = [new Storey { Clear = 4 }, new Storey { Clear = 4 }],
            Roof = new RoofStyle { Form = RoofForm.Gable, Pitch = 1 },
        };
        var world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, style);

        // The hall's upper storey wall, along the line the wing gave up. Every course of it is wall, from the
        // slab it stands on to its own eave: the wing's roof reaches the line and gets no further.
        for (var course = 1; course <= 4; course++)
            foreach (var x in new[] { 2, 4 })
                await Assert.That(world.GetBlock(x, FloorY + 5 + course, 6).Id).IsNotEqualTo(Blocks.Air);
    }

    /// <summary>A material that inks a cell whose ring bends at least <paramref name="Angle"/> degrees, so a
    /// stamped wall reports the turn it was painted with. It is what <see cref="WallFrameMaterial"/> reads, on
    /// its own: a frame also inks the courses at the top and bottom of a wall, which would ink every cell here
    /// and say nothing about the corner.</summary>
    private sealed record TurnProbe(int Angle) : TerrainMaterial
    {
        public override (int Id, int Data) Resolve(in BucketContext ctx)
            => (ctx.PerimeterTurn >= Angle ? Blocks.Stone : Blocks.Dirt, 0);
    }

    /// <summary>A wall reads the bend at its corners exactly as the terrain beside it reads the same outline —
    /// one walk of one ring, so a building and the plateau it stands on cannot frame differently.
    ///
    /// <para>The narrow spans are the ones that carry it. A closed form sees only the corner nearest a cell, so
    /// on a wall shorter than twice the measuring window it reports one bend where the ring turns two: over a
    /// five-wide side it disagrees with the walk by 57° at the middle, and a five-deep house then frames six of
    /// its fourteen inked cells differently at a threshold of ninety. The wider spans hold the other half of
    /// the claim — that reading the ring off a walk leaves an ordinary building's corners where they were.</para>
    /// </summary>
    [Test]
    [Arguments(11, 5, 60)]      // both corners of the short side inside one window
    [Arguments(11, 5, 90)]
    [Arguments(7, 9, 45)]
    [Arguments(7, 9, 60)]
    [Arguments(21, 9, 45)]
    [Arguments(13, 13, 45)]
    [Arguments(9, 9, 60)]
    public async Task A_wall_bends_where_the_traced_ring_does(int width, int depth, int angle)
    {
        var style = new HouseStyle { Wall = RoomPart.Of(new TurnProbe(angle), 5), Post = null };
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, width, depth)), FloorY, style);

        // Any course of the wall answers, so a cell the doorway took lower down is still read at the top.
        var inked = new HashSet<Column>();
        foreach (var (x, z) in Perimeter(width, depth))
            for (var y = FloorY + 1; y <= FloorY + style.WallCourses; y++)
                if (world.GetBlock(x, y, z).Id == Blocks.Stone) inked.Add((x, z));

        var ring = GridBoundary.TracePerimeter(Cells(width, depth));
        var expected = GridBoundary.Turns(ring, GridBoundary.CornerWindow)
            .Where(cell => (int)Math.Round(cell.Value) >= angle)
            .Select(cell => cell.Key).ToHashSet();

        await Assert.That(inked.OrderBy(c => c.X).ThenBy(c => c.Z))
            .IsEquivalentTo(expected.OrderBy(c => c.X).ThenBy(c => c.Z));
    }

    [Test]
    [Arguments(1, 0)]
    [Arguments(2, 1)]
    [Arguments(3, 1)]
    [Arguments(4, 1)]
    public async Task The_eave_takes_the_roofs_own_material_the_courses_it_reaches_into_the_wall(
        int pitch, int overlap)
    {
        // A column's underside is its crown less the drop to the deepest neighbour the roof covers, and at the
        // eave that neighbour is the overhang, which falls one course at a pitch of 1 and two at any steeper
        // one — so the eave reaches one course under the wall top and stays there however steep the roof gets.
        // The invariant is that those courses are roof and not wall: walls outranking roofs there showed a
        // stripe of wall under the overhang.
        var wall = new SolidMaterial(Blocks.Planks);
        var roof = new SolidMaterial(Blocks.Cobblestone);
        var style = new HouseStyle
        {
            Wall = RoomPart.Of(wall, 5),
            Post = null,
            Roof = new RoofStyle { Pitch = pitch, Overhang = 1, Body = roof, Verge = roof },
        };
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan(ColumnRect.FromSize(0, 0, 12, 9)), FloorY, style);

        var wallTop = FloorY + style.WallCourses;
        for (var course = 0; course < overlap; course++)
            await Assert.That(world.GetBlock(7, wallTop - course, 0).Id).IsEqualTo(Blocks.Cobblestone);
        // And no further: the course under the overlap is still wall, so the roof came down to the wall
        // rather than through it.
        await Assert.That(world.GetBlock(7, wallTop - overlap, 0).Id).IsEqualTo(Blocks.Planks);
    }

    [Test]
    public async Task A_steep_eave_still_leaves_the_house_sealed()
    {
        // The eave courses change hands, so the one thing that must not change is that they are still filled.
        var world = House(12, 9, new HouseStyle
        {
            Roof = new RoofStyle { Pitch = 4, Overhang = 1 },
            Doorway = new Doorway { Door = DoorMaterial.StainedGlass },
        });
        await Assert.That(Leaks(world, 12, 9)).IsFalse();
    }

    /// <summary>Every house the library seeds, and each again with a compass front named on the style — the styles
    /// a map binds to its rooms, which are fanned across the orbit.</summary>
    public static IEnumerable<Func<(string Name, HouseStyle Style)>> RoomStyles()
    {
        var styles = PgmStudio.Build.SeedFolder.Houses.ToList();
        styles.Add(("spawn", HouseStyle.Spawn));
        styles.Add(("wool", HouseStyle.Wool));
        foreach (var (name, style) in styles.ToList())
            styles.Add((name + " fronting -z", style with { Front = Side.North }));
        return styles.Select(named => (Func<(string Name, HouseStyle Style)>)(() => named));
    }

    /// <summary>Pieces of both parities on both axes, with a door on every wall. Each image's frame is resolved by itself, as the fan does.</summary>
    [Test]
    [MethodDataSource(nameof(RoomStyles))]
    public async Task Every_image_of_a_room_is_the_authored_house_turned((string Name, HouseStyle Style) named)
    {
        var pieces = new[]
        {
            (Rect: new ColumnRect(-10, -80, 10, -65), MarkerX: 0.0, MarkerZ: -72.0),
            (Rect: new ColumnRect(-12, -20, -2, -8), MarkerX: -7.0, MarkerZ: -14.0),
            (Rect: new ColumnRect(-11, -19, -2, -8), MarkerX: -6.5, MarkerZ: -13.5),
            (Rect: new ColumnRect(-30, -9, -14, 9), MarkerX: -22.0, MarkerZ: 0.0),
        };
        var faults = new List<string>();
        foreach (var fold in new[] { FoldMode.Rot90, FoldMode.MirrorX, FoldMode.MirrorZ, FoldMode.MirrorD1 }.Select(mode => new Fold(mode)))
            foreach (var piece in pieces)
                foreach (var door in Sides.All)
                {
                    var authored = ImageOf(0);
                    for (var k = 1; k < fold.Order; k++)
                    {
                        var (image, frame) = (ImageOf(k), fold.Images(default).ElementAt(k));
                        if (piece.Rect.Grown(4).Cells().SelectMany(at => Enumerable.Range(FloorY - 4, 54).Select(y => (at, y)))
                            .Any(cell => Turned(authored, frame, cell.at, cell.y) != image.GetBlock(frame.ToMap(cell.at).X, cell.y, frame.ToMap(cell.at).Z)))
                            faults.Add($"{named.Name} {piece.Rect.Width}x{piece.Rect.Depth} door {door.Word()} {fold.Mode} image {k}");
                    }

                    VoxelWorld ImageOf(int k)
                    {
                        var (markerX, markerZ) = fold.Point(piece.MarkerX, piece.MarkerZ, k);
                        var room = RoomFrames.Resolve(fold.Image(piece.Rect, k), null, shellBound: true, markerX, markerZ,
                            [new AskedDoor(door.Turned(fold.ImageTurn(k)))], spawn: true, out _)! with { Reflected = fold.Reflects(k) };
                        var world = new VoxelWorld();
                        var carry = fold.Images(default).ElementAt(k);
                        var house = StatedHouse.OfRoom(room, [], FloorY, named.Style, -1, carry);
                        Placer.Place(world, new WorldProvenance(), HouseRecipe.Build(house), house.PlacedBy(carry), new PieceId(PieceKinds.Spawn, "spawn", k));
                        return world;
                    }
                }
        await Assert.That(faults).IsEmpty();

        static (int Id, int Data) Turned(VoxelWorld world, Frame frame, Column at, int y)
        {
            var (id, data) = world.GetBlock(at.X, y, at.Z);
            return (id, BlockGeometry.Turned(id, data, frame.Turn));
        }
    }

    private static IEnumerable<Column> Cells(int width, int depth)
    {
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                yield return (x, z);
    }

    private static IEnumerable<Column> Perimeter(int width, int depth)
        => Cells(width, depth).Where(c => c.X == 0 || c.X == width - 1 || c.Z == 0 || c.Z == depth - 1);

    /// <summary>A door stated on a wing's outer wall is cut there, and where two walls face its way and both hold
    /// its place along them, the line it was stated on picks the one. The plan is a C opening to +x: a spine
    /// down x 0..3 and two arms out to x 9, so a −z wall stands at z 0 across the top and another at z 9, the
    /// lower arm's inner face.</summary>
    [Test]
    public async Task A_door_stated_on_a_wings_wall_is_cut_in_the_wall_on_its_line()
    {
        var plan = new BuildingPlan([
            new Wing(ColumnRect.FromLast(0, 0, 3, 12), new WingSpec()), new Wing(ColumnRect.FromLast(4, 0, 9, 3), new WingSpec()), new Wing(ColumnRect.FromLast(4, 9, 9, 12), new WingSpec()),
        ]);
        var style = new HouseStyle { Doorway = new Doorway { Door = DoorMaterial.Air } };
        VoxelWorld Stamped(int? line)
        {
            var world = new VoxelWorld();
            LaidHouse.Into(world, plan, FloorY, style, doors: [new RoomDoor(Side.North, 6, 2, line)]);
            return world;
        }
        static bool Cut(VoxelWorld world, int z) =>
            Enumerable.Range(5, 4).Any(x => world.GetBlock(x, FloorY + 1, z).Id == Blocks.Air);

        var inner = Stamped(9);
        var outer = Stamped(0);

        await Assert.That(Cut(inner, 9)).IsTrue().Because("the door was stated on the lower arm's inner face");
        await Assert.That(Cut(inner, 0)).IsFalse();
        await Assert.That(Cut(outer, 0)).IsTrue();
        await Assert.That(Cut(outer, 9)).IsFalse();
    }

    private static readonly HouseStyle Stairs = new()
    {
        Roof = new RoofStyle
        {
            Stair = Blocks.SpruceStairs, Body = new SolidMaterial(Blocks.Planks, 1), Verge = new SolidMaterial(Blocks.Planks, 5),
        },
    };

    /// <summary>A hall of 17 by 8 with a wing of 7 by 8 running into its long side.</summary>
    private static Dictionary<Column, (int Y, int Id)> RoofTops(HouseStyle style)
    {
        var world = new VoxelWorld();
        LaidHouse.Into(world, new BuildingPlan([new Wing(ColumnRect.FromSize(0, 0, 17, 8)), new Wing(ColumnRect.FromSize(5, 8, 7, 8))]), FloorY, style);
        return ColumnRect.FromSize(0, 0, 17, 16).Grown(2).Cells()
            .Select(at => (at, Y: Enumerable.Range(0, 48).Select(up => FloorY + 47 - up).FirstOrDefault(y => world.GetBlock(at.X, y, at.Z).Id != Blocks.Air)))
            .Where(top => top.Y > 0).ToDictionary(top => top.at, top => (top.Y, world.GetBlock(top.at.X, top.Y, top.at.Z).Id));
    }

    [Test]
    public async Task The_rim_runs_through_the_corner_where_two_eaves_meet()
    {
        var tops = RoofTops(Stairs);
        var edge = tops.Where(top => top.Key.Beside(Neighbours.Eight).Any(next => !tops.ContainsKey(next))).ToList();

        await Assert.That(edge.Where(top => top.Value.Id != Blocks.DarkOakStairs && !Blocks.Is(top.Value.Id, BlockTag.Slab)).Select(top => top.Key)).IsEmpty();
    }

    [Test]
    [Arguments(RoofForm.Gable, 1)]
    [Arguments(RoofForm.Gable, 2)]
    [Arguments(RoofForm.Hip, 1)]
    public async Task A_roof_in_stairs_shows_no_whole_block(RoofForm form, int pitch)
    {
        var tops = RoofTops(Stairs with { Roof = Stairs.Roof with { Form = form, Pitch = pitch } });

        await Assert.That(tops.Where(top => top.Value.Id == Blocks.Planks).Select(top => top.Key)).IsEmpty();
    }

    [Test]
    public async Task A_steep_wing_closes_every_step_where_it_runs_into_the_hall()
    {
        var world = new VoxelWorld();
        var plan = new BuildingPlan([new Wing(ColumnRect.FromSize(0, 0, 17, 8)), new Wing(ColumnRect.FromSize(5, 8, 7, 8))]);
        LaidHouse.Into(world, plan, FloorY, Stairs with { Roof = Stairs.Roof with { Pitch = 2 } });
        var tops = RoofTops(Stairs with { Roof = Stairs.Roof with { Pitch = 2 } });
        var open = from at in plan.Cells
                   from next in at.Beside()
                   where tops.ContainsKey(next)
                   from y in Enumerable.Range(0, 48).Select(up => FloorY + up)
                   where y > tops[next].Y && y < tops[at].Y && world.GetBlock(at.X, y, at.Z).Id == Blocks.Air
                   select (at, y);

        await Assert.That(open).IsEmpty();
    }

    private static HouseDesign Joined(int hallDepth, int wingWidth, int hallStoreys, bool projects, RoofForm form, out VoxelWorld world)
    {
        var style = Stairs with { Roof = Stairs.Roof with { Form = form }, Storeys = [new Storey(), new Storey()] };
        var plan = new BuildingPlan([
            new Wing(ColumnRect.FromSize(0, 0, 17, hallDepth), new WingSpec(StoreysHigh: hallStoreys, Ridge: RidgeAxis.AlongX)),
            new Wing(ColumnRect.FromSize(5, hallDepth, wingWidth, 8), new WingSpec(Ridge: RidgeAxis.AlongZ, Projects: projects))]);
        world = new VoxelWorld();
        LaidHouse.Into(world, plan, FloorY, style);
        return new HouseDesign(new StatedHouse(plan, FloorY, style));
    }

    /// <summary>The attic under a wing's ridge, filled outward from its middle, never reaches the open air.</summary>
    [Test]
    [Arguments(8, 6, 1, false, RoofForm.Gable)]
    [Arguments(8, 6, 1, true, RoofForm.Gable)]
    [Arguments(7, 9, 2, false, RoofForm.Gable)]
    [Arguments(8, 6, 2, false, RoofForm.Saltbox)]
    [Arguments(8, 7, 2, false, RoofForm.Gable)]
    public async Task The_attic_of_a_wing_is_closed_where_it_meets_its_hall(int hallDepth, int wingWidth, int hallStoreys, bool projects, RoofForm form)
    {
        var house = Joined(hallDepth, wingWidth, hallStoreys, projects, form, out var world);
        var start = (At: new Column(5 + wingWidth / 2, hallDepth + 4), Y: house.Roof.Wings[1].WallTop + 1);
        var (seen, edge) = (new HashSet<(Column At, int Y)> { start }, new Queue<(Column At, int Y)>([start]));
        while (edge.TryDequeue(out var here))
            foreach (var next in here.At.Beside().Select(at => (At: at, Y: here.Y)).Append((At: here.At, Y: here.Y + 1)).Append((At: here.At, Y: here.Y - 1)))
                if (next.Y >= start.Y && next.Y < FloorY + 40 && world.GetBlock(next.At.X, next.Y, next.At.Z).Id == Blocks.Air
                    && house.Body.Bounds.Grown(3).Contains(next.At) && seen.Add(next)) edge.Enqueue(next);

        await Assert.That(world.GetBlock(start.At.X, start.Y, start.At.Z).Id).IsEqualTo(Blocks.Air);
        await Assert.That(seen.Where(open => open.Y > FloorY + 30)).IsEmpty();
    }

    [Test]
    public async Task A_taller_wing_that_projects_stands_on_the_far_wall_of_its_hall_and_cuts_the_eave_in_front_of_it()
    {
        var house = Joined(8, 6, 1, projects: true, RoofForm.Gable, out var world);
        var (hall, wing) = (house.Roof.Wings[0], house.Roof.Wings[1]);
        var farWall = ColumnRect.FromSize(5, 0, 6, 1).Cells().ToList();
        var laid = ColumnRect.FromSize(-1, -1, 19, 1).Cells().Where(at => world.GetBlock(at.X, hall.Field.At(at).Crown, at.Z).Id == Blocks.DarkOakStairs);

        await Assert.That(farWall.Where(at => world.GetBlock(at.X, wing.WallTop, at.Z).Id == Blocks.Air)).IsEmpty();
        await Assert.That(laid.Select(at => at.X)).IsEquivalentTo([.. Enumerable.Range(-1, 6), .. Enumerable.Range(11, 7)]);
    }

    [Test]
    public async Task A_lower_wing_that_projects_leaves_the_far_wall_of_its_hall_as_it_was()
    {
        var hall = new Wing(ColumnRect.FromSize(0, 0, 17, 8), new WingSpec(Ridge: RidgeAxis.AlongX));
        var style = Stairs with { Storeys = [new Storey(), new Storey()] };
        var worlds = new[] { false, true }.Select(projects =>
        {
            var world = new VoxelWorld();
            LaidHouse.Into(world, new BuildingPlan([hall, new Wing(ColumnRect.FromSize(5, 8, 6, 8), new WingSpec(1, Projects: projects))]), FloorY, style);
            return world;
        }).ToList();
        var changed = from at in ColumnRect.FromSize(-1, -1, 19, 2).Cells()
                      from y in Enumerable.Range(FloorY, 30)
                      where worlds[0].GetBlock(at.X, y, at.Z) != worlds[1].GetBlock(at.X, y, at.Z)
                      select (at, y);

        await Assert.That(changed).IsEmpty();
    }

    [Test]
    [Arguments(7, 9, 2, RoofMeeting.Crosses)]
    [Arguments(8, 6, 1, RoofMeeting.Ends)]
    [Arguments(8, 6, 2, RoofMeeting.Marches)]
    public async Task A_wing_meets_its_hall_by_which_of_the_two_stands_higher(int hallDepth, int wingWidth, int hallStoreys, RoofMeeting how)
    {
        var roof = Joined(hallDepth, wingWidth, hallStoreys, projects: false, RoofForm.Gable, out _).Roof;

        await Assert.That(roof.MeetingAt(roof.Wings[1], Side.North)).IsEqualTo(how);
    }
}
