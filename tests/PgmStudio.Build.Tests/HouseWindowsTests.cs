using PgmStudio.Geom;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Tests;

/// <summary>
/// Where windows go and what is written into them. Seating is the half that has to be right — a window is cut
/// out of a wall that already stands, so a badly placed one takes a corner post out of the building or opens
/// into the doorway beside it — and the dressing is the half that is easy to get subtly wrong, because a stair
/// turned the wrong way is a solid patch of wall rather than a light.
/// </summary>
public sealed class HouseWindowsTests
{
    private static void Cut(VoxelWorld world, WindowSeat seat, WindowStyle style, int floorY)
    {
        foreach (var (x, y, z, id, data) in HouseWindows.Cut(seat, style, floorY)) world.SetBlock(x, y, z, id, data);
    }

    private const int FloorY = 64;

    /// <summary>The runs of wall a plain rectangle stands in — four, one per side.</summary>
    private static IReadOnlyList<WallSegment> Walls(int width = 15, int depth = 11)
        => new BuildingPlan(ColumnRect.FromLast(0, 0, width - 1, depth - 1)).Segments;

    /// <summary>One wall of a rectangle, named the way a rectangle lets it be named.</summary>
    private static WallSegment Wall(Side facing, int width = 15, int depth = 11)
        => Walls(width, depth).First(wall => wall.Facing == facing);

    private static List<WindowSeat> Seats(
        WindowStyle style, int width = 15, int depth = 11, int wallExtent = 7,
        IReadOnlyList<WallOpening>? doors = null)
        => HouseWindows.Seats(style, Walls(width, depth), wallExtent, doors);

    [Test]
    public async Task No_window_is_cut_through_a_corner()
    {
        // A corner is what holds the building up, and it is the one cell a wall run must never offer.
        foreach (var seat in Seats(WindowStyle.Glazed))
        {
            var (lo, hi) = seat.Wall.Facing is Side.North or Side.South ? (0, 14) : (0, 10);
            await Assert.That(seat.Lo).IsGreaterThan(lo);
            await Assert.That(seat.Lo + seat.Width - 1).IsLessThan(hi);
        }
    }

    [Test]
    public async Task Windows_are_spread_evenly_and_centred_on_the_wall_they_are_cut_in()
    {
        var seats = Seats(WindowStyle.Glazed).Where(seat => seat.Wall.Facing == Side.North).ToList();
        await Assert.That(seats.Count).IsGreaterThan(1);

        // Centred: what is left over is split between the two ends rather than piling up at one of them.
        var frontGap = seats[0].Lo - 1;
        var backGap = 13 - (seats[^1].Lo + seats[^1].Width - 1);
        await Assert.That(Math.Abs(frontGap - backGap)).IsLessThanOrEqualTo(1);

        // Evenly: one stride, not a run that starts wherever the last one ended.
        var strides = seats.Zip(seats.Skip(1), (a, b) => b.Lo - a.Lo).Distinct().ToList();
        await Assert.That(strides.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_window_that_would_meet_a_doorway_is_dropped_rather_than_shifted()
    {
        var doors = new[] { new WallOpening(Wall(Side.North), 6, 2) };
        var front = (WindowSeat seat) => seat.Wall.Facing == Side.North;
        var withDoor = Seats(WindowStyle.Glazed, doors: doors).Where(front).ToList();
        var without = Seats(WindowStyle.Glazed).Where(front).ToList();

        // Shifting the one that clashes would break the spacing of every window after it to save one; the gap
        // where a door is reads as intended, so the survivors keep exactly the seats they always had.
        await Assert.That(withDoor.Count).IsLessThan(without.Count);
        foreach (var seat in withDoor) await Assert.That(without.Contains(seat)).IsTrue();
        // And none of the survivors touches the door or the block of wall either side of it.
        foreach (var seat in withDoor)
            await Assert.That(seat.Lo + seat.Width <= 5 || seat.Lo >= 9).IsTrue();
    }

    [Test]
    public async Task An_opening_that_will_not_fit_under_the_wall_top_is_not_cut_at_all()
    {
        // Better no windows than a band of holes running out through the eave.
        await Assert.That(Seats(WindowStyle.Band with { Sill = 6 }, wallExtent: 7)).IsEmpty();
        await Assert.That(Seats(WindowStyle.Band with { Sill = 5 }, wallExtent: 7)).IsNotEmpty();
    }

    [Test]
    public async Task Each_form_builds_at_the_size_its_geometry_needs()
    {
        // A lattice is 2×2 because the four missing quarters are the whole trick, and a band is three courses
        // because a sill and a lintel with nothing between them is not a window.
        await Assert.That((WindowStyle.Lattice with { Width = 6, Height = 4 }).Normalized()).IsEqualTo((2, 2));
        await Assert.That((WindowStyle.Band with { Width = 4, Height = 9 }).Normalized()).IsEqualTo((4, 3));
        await Assert.That((WindowStyle.Glazed with { Width = 3, Height = 4 }).Normalized()).IsEqualTo((3, 4));
    }

    [Test]
    public async Task A_stair_lattice_turns_its_four_stairs_away_from_the_light_between_them()
    {
        var world = new VoxelWorld();
        Cut(world, new WindowSeat(Wall(Side.North, 15, 11), 4, 2, 2, 2), WindowStyle.Lattice, 64);

        // The raised half of each stair sits on the outside of the group, so the quarter each is missing points
        // at the centre and the four missing quarters meet there.
        await Assert.That(world.GetBlock(4, 66, 0)).IsEqualTo((Blocks.OakStairs, Blocks.StairWest));
        await Assert.That(world.GetBlock(5, 66, 0)).IsEqualTo((Blocks.OakStairs, Blocks.StairEast));
        await Assert.That(world.GetBlock(4, 67, 0))
            .IsEqualTo((Blocks.OakStairs, Blocks.StairWest | Blocks.StairUpsideDown));
        await Assert.That(world.GetBlock(5, 67, 0))
            .IsEqualTo((Blocks.OakStairs, Blocks.StairEast | Blocks.StairUpsideDown));
    }

    [Test]
    public async Task A_stair_lattice_turns_along_the_wall_it_is_cut_in()
    {
        // The same window in a wall running the other way climbs north and south rather than east and west: the
        // step faces along the wall, not out through it.
        var world = new VoxelWorld();
        Cut(world, new WindowSeat(Wall(Side.West, 15, 11), 4, 2, 2, 2), WindowStyle.Lattice, 64);

        await Assert.That(world.GetBlock(0, 66, 4)).IsEqualTo((Blocks.OakStairs, Blocks.StairNorth));
        await Assert.That(world.GetBlock(0, 66, 5)).IsEqualTo((Blocks.OakStairs, Blocks.StairSouth));
    }

    [Test]
    public async Task A_slab_band_is_a_sill_a_lintel_and_open_air_between_them()
    {
        var world = new VoxelWorld();
        Cut(world, new WindowSeat(Wall(Side.North, 15, 11), 4, 2, 2, 3), WindowStyle.Band, 64);

        for (var x = 4; x <= 5; x++)
        {
            await Assert.That(world.GetBlock(x, 66, 0)).IsEqualTo((Blocks.WoodenSlab, 0));
            await Assert.That(world.GetBlock(x, 67, 0).Id).IsEqualTo(Blocks.Air);
            await Assert.That(world.GetBlock(x, 68, 0)).IsEqualTo((Blocks.WoodenSlab, Blocks.SlabUpperHalf));
        }
    }

    [Test]
    public async Task A_pane_window_is_glazed_the_whole_way_across()
    {
        var world = new VoxelWorld();
        Cut(world, new WindowSeat(Wall(Side.South, 15, 11), 4, 2, 2, 2), WindowStyle.Glazed, 64);

        for (var x = 4; x <= 5; x++)
            for (var y = 66; y <= 67; y++)
                await Assert.That(world.GetBlock(x, y, 10).Id).IsEqualTo(Blocks.GlassPane);
    }

    [Test]
    public async Task A_style_that_asks_for_no_windows_seats_none()
    {
        await Assert.That(Seats(new WindowStyle())).IsEmpty();
    }

    // ── the beam over a doorway ─────────────────────────────────────────────────────────────────────

    private static DoorHeadStyle Arch => new()
    {
        Form = DoorHeadForm.Arched, Fill = DoorHeadFill.UpperSlab,
    };

    [Test]
    public async Task An_arched_head_turns_its_two_stairs_toward_the_opening_it_rounds()
    {
        // The upper half of a stair lattice doing the same trick for a different hole: each corner keeps its
        // raised half outward, so the quarter it is missing faces in and the two of them round the top off.
        await Assert.That(Arch.Piece(alongX: true, step: 0, width: 2))
            .IsEqualTo((Blocks.OakStairs, Blocks.StairWest | Blocks.StairUpsideDown));
        await Assert.That(Arch.Piece(alongX: true, step: 1, width: 2))
            .IsEqualTo((Blocks.OakStairs, Blocks.StairEast | Blocks.StairUpsideDown));

        // On a wall running the other way the pair turns with it, or both corners face along the wall's face.
        await Assert.That(Arch.Piece(alongX: false, step: 0, width: 2))
            .IsEqualTo((Blocks.OakStairs, Blocks.StairNorth | Blocks.StairUpsideDown));
    }

    [Test]
    public async Task A_wider_opening_is_spanned_between_its_corners()
    {
        // Five wide: a stair at each end and the middle carried across, since two corners do not reach.
        for (var step = 1; step <= 3; step++)
            await Assert.That(Arch.Piece(alongX: true, step, width: 5))
                .IsEqualTo((Blocks.WoodenSlab, Blocks.SlabUpperHalf));

        await Assert.That(Arch.Piece(alongX: true, step: 4, width: 5))
            .IsEqualTo((Blocks.OakStairs, Blocks.StairEast | Blocks.StairUpsideDown));

        // A solid fill is the same beam with weight — the whole cube rather than its upper half.
        var beam = Arch with { Fill = DoorHeadFill.Solid };
        await Assert.That(beam.Piece(alongX: true, step: 2, width: 5)).IsEqualTo((Blocks.Planks, 0));
    }

    [Test]
    [Arguments(2, 3, true)]
    [Arguments(5, 4, true)]
    [Arguments(1, 3, false)]     // one cell cannot hold two corners
    [Arguments(2, 2, false)]     // the head would take the last of the clear
    public async Task A_head_is_only_laid_where_the_opening_can_spare_the_course(int width, int height, bool fits)
    {
        await Assert.That(Arch.Fits(width, height)).IsEqualTo(fits);
        await Assert.That(new DoorHeadStyle().Fits(width, height)).IsFalse();   // naming no form lays none
    }

    [Test]
    public async Task No_window_sits_against_a_corner_post()
    {
        // Clearing the corner cell is not enough: an opening starting in the very next cell still meets the
        // post, and a window against the post reads as a hole knocked through the frame. The post wants a
        // block of wall beside it before anything is taken out.
        foreach (var (width, depth) in new[] { (9, 7), (15, 11), (11, 11) })
        {
            var seats = Seats(WindowStyle.Glazed, width, depth);
            await Assert.That(seats).IsNotEmpty();
            foreach (var seat in seats)
            {
                var span = seat.Wall.Facing is Side.North or Side.South ? width : depth;
                await Assert.That(seat.Lo).IsGreaterThanOrEqualTo(2);
                await Assert.That(seat.Lo + seat.Width - 1).IsLessThanOrEqualTo(span - 3);
            }
        }
    }

    [Test]
    public async Task A_wall_with_no_room_for_the_margin_takes_no_window()
    {
        // Five across leaves one cell once both margins are kept, so a two-wide window does not fit — and the
        // wall is left whole rather than the margin being quietly given up to seat one.
        await Assert.That(Seats(WindowStyle.Glazed, width: 5, depth: 5)).IsEmpty();
    }

    // ── the arched opening ─────────────────────────────────────────────────────────────────────────
    /// <summary>An arch is its two top corners and nothing else: an upside-down stair at each end of the
    /// opening's <em>top</em> course, every other cell of it left as light. The upside-down flag is what makes
    /// it an arch rather than a pair of steps — the full half is the top of the cube and the quarter each is
    /// missing faces into the opening.</summary>
    [Test]
    [Arguments(2, 2)]
    [Arguments(2, 3)]
    [Arguments(3, 3)]
    public async Task An_arched_window_carries_stairs_only_in_the_top_corners(int width, int height)
    {
        var style = new WindowStyle
        {
            Form = WindowForm.Arched,
            Width = width, Height = height, Sill = 2, Spacing = 3,
        };
        var (builtWidth, builtHeight) = style.Normalized();
        var world = new VoxelWorld();
        var seat = new WindowSeat(Wall(Side.North, 13, 9), 3, builtWidth, 2, builtHeight);
        Cut(world, seat, style, FloorY);

        for (var step = 0; step < builtWidth; step++)
            for (var course = 0; course < builtHeight; course++)
            {
                var (id, data) = world.GetBlock(seat.Lo + step, FloorY + 2 + course, 0);
                var corner = course == builtHeight - 1 && (step == 0 || step == builtWidth - 1);
                if (corner)
                {
                    await Assert.That(id).IsEqualTo(Blocks.OakStairs);
                    await Assert.That(data & Blocks.StairUpsideDown).IsEqualTo(Blocks.StairUpsideDown);
                }
                else
                {
                    await Assert.That(id).IsEqualTo(Blocks.Air);
                }
            }
    }

    /// <summary>Two corners are the whole of an arch and one cell cannot hold both, and a head that took the
    /// only course would be an arch over nothing — so the form states its own least size whatever it is
    /// asked for.</summary>
    [Test]
    [Arguments(1, 1, 2, 2)]
    [Arguments(1, 4, 2, 4)]
    [Arguments(5, 1, 5, 2)]
    public async Task An_arch_is_never_narrower_than_two_or_shorter_than_two(
        int askedWidth, int askedHeight, int builtWidth, int builtHeight)
    {
        var built = new WindowStyle
        {
            Form = WindowForm.Arched, Width = askedWidth, Height = askedHeight,
        }.Normalized();

        await Assert.That(built.Width).IsEqualTo(builtWidth);
        await Assert.That(built.Height).IsEqualTo(builtHeight);
    }

    /// <summary>
    /// <b>One arch, and the span is the whole of what a door's and a window's differ by.</b> Both round the
    /// two top corners off the same way; over a doorway the middle is a beam carrying the wall, and over a
    /// window it is light, because there is no wall there to carry.
    /// </summary>
    [Test]
    public async Task An_arch_differs_over_a_door_and_a_window_only_in_what_spans_it()
    {
        var beam = new BlockState(Blocks.WoodenSlab, BlockGeometry.Slab(0, upper: true));

        for (var step = 0; step < 4; step++)
        {
            var over = PgmStudio.Build.Recipes.Houses.Arch.Piece(alongX: true, step, width: 4, beam);
            var under = PgmStudio.Build.Recipes.Houses.Arch.Piece(alongX: true, step, width: 4, BlockState.Air);
            var corner = step is 0 or 3;

            await Assert.That((step, over == under)).IsEqualTo((step, corner));
            if (corner) continue;
            await Assert.That((step, over.Id, under.Id)).IsEqualTo((step, Blocks.WoodenSlab, Blocks.Air));
        }

        // Two cells wide is corners and nothing else, so the two arches are the same block for block.
        for (var step = 0; step < 2; step++)
            await Assert.That(PgmStudio.Build.Recipes.Houses.Arch.Piece(true, step, 2, beam))
                .IsEqualTo(PgmStudio.Build.Recipes.Houses.Arch.Piece(true, step, 2, BlockState.Air));
    }
}
