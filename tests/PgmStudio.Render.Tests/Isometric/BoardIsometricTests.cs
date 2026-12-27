using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Render.Image;
using PgmStudio.Render.Isometric;

namespace PgmStudio.Render.Tests.Isometric;

/// <summary>
/// A board drawn from its corners. The isometric cannot see under a roof; the x-ray draws only what lines a
/// roofed void, ceiling lifted, so a lamp in a chamber is in the picture and the ground over it is not; a box
/// frames either picture without changing what the void scan finds; and the void scan names a chamber by its
/// own blocks, sealed until something opens it to the sky.
///
/// <para>Driven over one chamber: a stone slab ten blocks square and ten deep on a ground layer, a 4×4×4 room
/// hollowed out of it at x, y and z 3 to 6, and a gold lamp hanging in the room at (4, 5, 4) on a layer of its
/// own.</para>
/// </summary>
public sealed class BoardIsometricTests
{
    private const int Stone = 1, Gold = 41, Scale = 4;

    private sealed record Board(VoxelWorld World, HashSet<BlockPlace>? Ground);

    private static Board Chamber(Action<Board>? also = null)
    {
        var board = new Board(new VoxelWorld(), []);
        for (var x = 0; x < 10; x++)
            for (var z = 0; z < 10; z++)
                for (var y = 0; y <= 9; y++)
                {
                    if (x is >= 3 and <= 6 && z is >= 3 and <= 6 && y is >= 3 and <= 6) continue;
                    board.World.SetBlock(x, y, z, Stone);
                    board.Ground!.Add((x, y, z));
                }
        board.World.SetBlock(4, 5, 4, Gold);
        also?.Invoke(board);
        return board;
    }

    private static byte[]? Isometric(Board board, BlockCuboid? within = null) =>
        BoardIsometric.Isometric(board.World, 0, Scale, "chamber", within);

    private static (byte[] Png, IReadOnlyList<BoardIsometric.Cavity> Cavities)? XRay(
        Board board, BlockCuboid? within = null, int quarter = 0) =>
        BoardIsometric.XRay(board.World, board.Ground, quarter, Scale, "chamber", within);

    private static (IReadOnlyList<BoardIsometric.Cavity> Cavities, int Blocks) Scan(Board board) =>
        BoardIsometric.Scan(board.World, board.Ground);

    /// <summary>How many pixels of the picture are the gold's own yellow, or near enough to it that a reader
    /// sees gold — what a lamp drawn under one pale skin of veil still is, and a lamp washed out is not.</summary>
    private static int Gilded(byte[] png)
    {
        var image = PngReader.Decode(png);
        var count = 0;
        for (var offset = 0; offset + 3 < image.Rgba.Length; offset += 4)
        {
            int red = image.Rgba[offset], green = image.Rgba[offset + 1], blue = image.Rgba[offset + 2];
            if (red - blue > 80 && green - blue > 70) count++;
        }
        return count;
    }

    /// <summary>How many pixels of the picture are not its background.</summary>
    private static int Painted(byte[] png)
    {
        var image = PngReader.Decode(png);
        var count = 0;
        for (var offset = 0; offset + 3 < image.Rgba.Length; offset += 4)
            if (image.Rgba[offset] != 0xF7 || image.Rgba[offset + 1] != 0xF7 || image.Rgba[offset + 2] != 0xF4) count++;
        return count;
    }

    /// <summary>A picture with no name keeps no room for a caption, so the drawing fills a small card.</summary>
    [Test]
    public async Task A_picture_with_no_name_leaves_six_pixels_round_the_drawing()
    {
        var world = new VoxelWorld();
        world.SetBlock(0, 0, 0, Stone);

        var bare = PngReader.Decode(BoardIsometric.Isometric(world, 0, Scale, "")!);
        var rows = Enumerable.Range(0, bare.Height).Where(y => Enumerable.Range(0, bare.Width)
            .Any(x => bare.Rgba[((y * bare.Width) + x) * 4] != 0xF7)).ToList();

        await Assert.That((rows[0], bare.Height - 1 - rows[^1])).IsEqualTo((6, 6));
    }

    [Test]
    public async Task The_isometric_cannot_see_into_a_roofed_room()
    {
        var png = Isometric(Chamber());

        await Assert.That(png).IsNotNull();
        await Assert.That(Gilded(png!)).IsEqualTo(0);
    }

    [Test]
    public async Task The_x_ray_lifts_the_ceiling_off_a_room_and_draws_what_stands_in_it()
    {
        var xray = XRay(Chamber());

        await Assert.That(xray).IsNotNull();
        await Assert.That(Gilded(xray!.Value.Png)).IsGreaterThan(0);
    }

    /// <summary>Gold laid on the ground in a corner far from the room is not the room's lining, so the x-ray
    /// draws the same gold with it as without it, where the isometric shows it.</summary>
    [Test]
    public async Task The_x_ray_draws_nothing_that_does_not_line_a_void()
    {
        var gilded = Chamber(also: board => board.World.SetBlock(0, 10, 0, Gold));

        await Assert.That(Gilded(Isometric(gilded)!)).IsGreaterThan(0);
        await Assert.That(Gilded(XRay(gilded)!.Value.Png))
            .IsEqualTo(Gilded(XRay(Chamber())!.Value.Png));
    }

    /// <summary>The same room with its roof laid by no layer is a building's room rather than the ground's, so
    /// the void scan still names it and the x-ray, which draws the underground, has nothing to draw.</summary>
    [Test]
    public async Task A_room_a_building_roofs_is_not_underground()
    {
        var housed = Chamber(also: board => board.Ground!.RemoveWhere(block => block.Y >= 7));

        await Assert.That(Scan(housed).Cavities.Single().Underground).IsFalse();
        await Assert.That(XRay(housed)).IsNull();
    }

    [Test]
    public async Task A_board_with_nothing_roofed_has_no_x_ray()
    {
        var shafted = Chamber(also: board =>
        {
            for (var x = 3; x <= 6; x++)
                for (var z = 3; z <= 6; z++)
                    for (var y = 7; y <= 9; y++) board.World.SetBlock(x, y, z, 0);
        });

        await Assert.That(XRay(shafted)).IsNull();
    }

    /// <summary>A box over one corner of the slab draws fewer cubes than the whole board, and a box over empty
    /// sky draws nothing. Counted in painted pixels, since a picture is never narrower than its caption.</summary>
    [Test]
    public async Task A_box_frames_the_isometric_to_what_is_inside_it()
    {
        var whole = Painted(Isometric(Chamber())!);
        var corner = Painted(Isometric(Chamber(), BlockCuboid.FromLast(0, 0, 0, 2, 9, 2))!);

        await Assert.That(corner * 2).IsLessThan(whole);
        await Assert.That(Isometric(Chamber(), BlockCuboid.FromLast(0, 50, 0, 9, 60, 9)))
            .IsNull();
    }

    /// <summary>The voids are found over the whole board and only the drawing is framed, so a box that cuts the
    /// room through still draws it as the sealed room it is, and one clear of it has no lining to draw.</summary>
    [Test]
    public async Task A_box_frames_the_x_ray_without_changing_the_voids_it_names()
    {
        var (scanned, _) = Scan(Chamber());
        var cut = XRay(Chamber(), BlockCuboid.FromLast(0, 0, 0, 4, 9, 9));

        await Assert.That(cut).IsNotNull();
        await Assert.That(cut!.Value.Cavities).IsEquivalentTo(scanned);
        await Assert.That(XRay(Chamber(), BlockCuboid.FromLast(8, 0, 8, 9, 9, 9))).IsNull();
    }

    [Test]
    public async Task A_sealed_chamber_is_named_by_its_own_blocks()
    {
        var (cavities, blocks) = Scan(Chamber());

        await Assert.That(cavities.Count).IsEqualTo(1);
        // Sixty-four blocks of room, one of them the lamp.
        await Assert.That(cavities[0]).IsEqualTo(new BoardIsometric.Cavity(63, (3, 3, 3), (6, 6, 6), Sealed: true, Underground: true));
        await Assert.That(blocks).IsEqualTo(10 * 10 * 10 - 64 + 1);
        await Assert.That(BoardIsometric.VoidText(cavities, blocks)).Contains("SEALED");
    }

    [Test]
    public async Task A_shaft_to_the_sky_opens_the_chamber_and_takes_its_own_column_out_of_it()
    {
        var shafted = Chamber(also: board =>
        {
            for (var y = 7; y <= 9; y++) board.World.SetBlock(6, y, 6, 0);
        });

        var (cavities, _) = Scan(shafted);

        // The shaft's column has nothing over it, so its four blocks of room are open air rather than roofed.
        await Assert.That(cavities.Single()).IsEqualTo(new BoardIsometric.Cavity(59, (3, 3, 3), (6, 6, 6), Sealed: false, Underground: true));
    }

    [Test]
    public async Task Air_under_a_cloud_is_not_a_room_and_a_pocket_too_small_to_stand_in_is_not_named()
    {
        var clouded = Chamber(also: board =>
        {
            for (var x = 0; x < 10; x++)
                for (var z = 0; z < 10; z++)
                    board.World.SetBlock(x, 10 + BoardIsometric.TallestRoom + 1, z, Stone);
            for (var y = 4; y < 4 + BoardIsometric.SmallestCavity - 1; y++) board.World.SetBlock(8, y, 8, 0);
        });

        var (cavities, _) = Scan(clouded);

        await Assert.That(cavities.Count).IsEqualTo(1);
        await Assert.That(cavities[0].Cells).IsEqualTo(63);
    }

    [Test]
    public async Task The_void_scan_names_the_world_s_own_blocks_from_every_corner()
    {
        var built = Chamber(also: board =>
        {
            for (var y = 7; y <= 9; y++) board.World.SetBlock(6, y, 6, 0);
        });
        var (scanned, _) = Scan(built);

        for (var quarter = 1; quarter < BoardIsometric.Corners.Count; quarter++)
            await Assert.That(XRay(built, quarter: quarter)!.Value.Cavities)
                .IsEquivalentTo(scanned).Because($"from the {BoardIsometric.Corners[quarter]}");
    }

    /// <summary>Twenty rooms of one size, side by side along x: the scan meets them west to east, and two voids
    /// of one size keep that order, so a board reads back the same way twice.</summary>
    [Test]
    public async Task Voids_of_one_size_come_back_in_the_order_the_scan_meets_them()
    {
        var world = new VoxelWorld();
        for (var x = 0; x < 82; x++)
            for (var z = 0; z < 6; z++)
                for (var y = 0; y <= 6; y++)
                    if (!(x % 4 is 2 or 3 && z is 2 or 3 && y is 3 or 4)) world.SetBlock(x, y, z, Stone);
        
        var (cavities, _) = Scan(new Board(world, null));

        await Assert.That(cavities.Count).IsEqualTo(20);
        await Assert.That(cavities.Select(cavity => cavity.Min.X)
            .SequenceEqual(Enumerable.Range(0, 20).Select(room => 2 + 4 * room))).IsTrue();
    }

    [Test]
    public async Task A_world_with_no_block_draws_nothing()
    {
        var empty = new Board(new VoxelWorld(), null);

        await Assert.That(Isometric(empty)).IsNull();
        await Assert.That(XRay(empty)).IsNull();
        await Assert.That(Scan(empty).Blocks).IsEqualTo(0);
    }
}
