using PgmStudio.Vocabulary;
using PgmStudio.World;
using fNbt;
using PgmStudio.Intent;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Build.Houses;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;

namespace PgmStudio.Build.Tests;

/// <summary>
/// Spawn cube + auto-wired monuments: the shell is stamped over its frame, and each captured wool becomes
/// a bedrock pedestal + air cell + wool-colour glass cap + label sign, seated by
/// <see cref="RoomFrames.Interior"/> (door-wall corners first, then back-wall corners, then the walls
/// fill). Baseline frame: 10×10 piece centred on (0,0), floor y=64, door facing -Z.
/// </summary>
public sealed class SpawnStructureStamperTests
{
    private static readonly PieceId Spawn = new("spawn", "red", 0);

    // The wool cell of every monument a stamped room carries, read from the build record.
    private static List<(int X, int Y, int Z)> Monuments(VoxelWorld world, SpawnStructure room)
    {
        var record = new WorldProvenance();
        SpawnStructureStamper.Stamp(world, room, record, Spawn);
        return [.. record.ChildrenOf(Spawn).Select(piece => record.LaidBox(piece.Id, StampParts.Pedestal)!.Value)
            .Select(pedestal => (pedestal.MinX, pedestal.MaxY, pedestal.MinZ))];
    }

    private static RoomFrame Baseline() => RoomFrames.Resolve(new ColumnRect(-5, -5, 5, 5), new ColumnRect(-4, -4, 4, 4), shellBound: true, 0, 0, [new AskedDoor(Side.North)], spawn: true, out _)!;

    [Test]
    public async Task A_joined_wing_is_built_onto_the_room()
    {
        var frame = Baseline();
        Wing[] wings = [new(frame.MinX, frame.MinZ, frame.MaxX - 1, frame.MaxZ - 1), new(frame.MaxX, -2, frame.MaxX + 3, 2)];
        var alone = new VoxelWorld();
        SpawnStructureStamper.Stamp(alone, new SpawnStructure { Frame = frame, FloorY = 64, TeamColor = 11 }, new WorldProvenance(), Spawn);
        var joined = new VoxelWorld();
        SpawnStructureStamper.Stamp(joined, new SpawnStructure { Frame = frame, FloorY = 64, TeamColor = 11, Wings = wings }, new WorldProvenance(), Spawn);

        var farWall = (X: frame.MaxX + 3, Y: 65, Z: 0);
        await Assert.That(alone.GetBlock(farWall.X, farWall.Y, farWall.Z).Item1).IsEqualTo(Blocks.Air);
        await Assert.That(joined.GetBlock(farWall.X, farWall.Y, farWall.Z).Item1).IsNotEqualTo(Blocks.Air)
            .Because("the joined wing's far wall stands");
    }

    [Test]
    public async Task One_wool_places_a_single_monument_at_a_door_wall_corner()
    {
        var w = new VoxelWorld();
        var placed = Monuments(w, new SpawnStructure
        { Frame = Baseline(), FloorY = 64, TeamColor = 11, CapturedWools = ["red"] });

        await Assert.That(placed.Count).IsEqualTo(1);
        var m = placed[0];
        await Assert.That(m.Y).IsEqualTo(66);   // air cell = floor + 2

        // Pedestal below the air cell, glass cap above — cap coloured with the wool (red = 14).
        await Assert.That(w.GetBlock(m.X, 65, m.Z)).IsEqualTo((Blocks.Bedrock, 0));
        await Assert.That(w.GetBlock(m.X, 66, m.Z)).IsEqualTo((Blocks.Air, 0));
        await Assert.That(w.GetBlock(m.X, 67, m.Z)).IsEqualTo((Blocks.StainedGlass, 14));

        // Door-wall corner: the interior row against the -Z wall (world z=-3).
        await Assert.That(m.Z).IsEqualTo(-3);
    }

    [Test]
    public async Task A_wool_takes_the_seat_the_room_states_and_its_sign_hangs_off_that_seats_wall()
    {
        var w = new VoxelWorld();
        var seats = RoomFrames.Interior(Baseline(), null, [(6, 3)], out _).Monuments;   // against the east wall
        var placed = Monuments(w, new SpawnStructure
        { Frame = Baseline(), FloorY = 64, TeamColor = 11, CapturedWools = ["red"], Seats = seats });

        await Assert.That((placed.Single().X, placed.Single().Z)).IsEqualTo((2, -1));
        await Assert.That(w.GetBlock(1, 65, -1).Id).IsEqualTo(Blocks.WallSign).Because("the sign hangs toward the room's centre");
    }

    [Test]
    public async Task Sign_faces_the_room_and_reads_place_the_colour_wool_here()
    {
        var w = new VoxelWorld();
        var placed = Monuments(w, new SpawnStructure
        { Frame = Baseline(), FloorY = 64, TeamColor = 11, CapturedWools = ["light_blue"] });
        var m = placed[0];

        // Sign is one cell toward centre from the pedestal (+Z), at pedestal height, facing south (data 3).
        await Assert.That(w.GetBlock(m.X, 65, m.Z + 1)).IsEqualTo((Blocks.WallSign, 3));

        var dir = Path.Combine(Path.GetTempPath(), "spawn_" + Guid.NewGuid().ToString("N"));
        try
        {
            AnvilRegionWriter.Write(w, dir);
            var signs = new List<NbtCompound>();
            foreach (var mca in Directory.GetFiles(dir, "*.mca"))
                foreach (var chunk in AnvilRegion.ReadChunks(mca))
                    if (chunk.Level.Get<NbtList>("TileEntities") is { } te)
                        signs.AddRange(te.OfType<NbtCompound>().Where(t => t.Get<NbtString>("id")?.Value == "Sign"));

            await Assert.That(signs.Count).IsEqualTo(1);
            var text = Enumerable.Range(1, 4).Select(i => signs[0].Get<NbtString>($"Text{i}")!.Value).ToArray();
            await Assert.That(text[0]).Contains("Place the");
            await Assert.That(text[1]).Contains("Light Blue");   // display name, bolded
            await Assert.That(text[1]).Contains("\"bold\":true");
            await Assert.That(text[2]).Contains("Wool");
            await Assert.That(text[3]).Contains("here!");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Test]
    public async Task Three_wools_use_both_door_corners_and_one_back_corner()
    {
        var w = new VoxelWorld();
        var placed = Monuments(w, new SpawnStructure
        { Frame = Baseline(), FloorY = 64, TeamColor = 11, CapturedWools = ["red", "green", "yellow"] });

        await Assert.That(placed.Count).IsEqualTo(3);
        // Door-wall corners sit near z=-3; the third (back wall) sits near z=+2.
        var zs = placed.Select(p => p.Z).OrderBy(z => z).ToArray();
        await Assert.That(zs[0]).IsEqualTo(-3);
        await Assert.That(zs[1]).IsEqualTo(-3);
        await Assert.That(zs[2]).IsEqualTo(2);
        // Distinct corners (perp columns differ).
        await Assert.That(placed.Select(p => (p.X, p.Z)).Distinct().Count()).IsEqualTo(3);
    }

    [Test]
    public async Task Minimum_room_seats_six_and_truncates_beyond_capacity()
    {
        // The 8×8-piece minimum: 4×4 interior, 2-wide door → 4 corners + 2 back-wall mids = 6 seats.
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 8, 8), footprint: null, shellBound: true, 4, 4, [new AskedDoor(Side.North)], spawn: true, out _)!;
        var w = new VoxelWorld();
        var placed = Monuments(w, new SpawnStructure
        { Frame = frame, FloorY = 64, TeamColor = 11, CapturedWools = ["red", "green", "yellow", "orange", "cyan", "purple", "lime"] });

        await Assert.That(placed.Count).IsEqualTo(6);
        // Every seat hugs a wall row of the interior [2,6): z ∈ {2,5}.
        await Assert.That(placed.All(p => p.Z is 2 or 5)).IsTrue();
        await Assert.That(placed.Select(p => (p.X, p.Z)).Distinct().Count()).IsEqualTo(6);
    }

    [Test]
    public async Task A_room_with_no_walls_keeps_its_spawn_and_monuments_and_gets_no_building()
    {
        // A 5×5 footprint holds a pad and its seats but not walls, so the frame resolves with none and the
        // bound style raises nothing. What a room is for is still stamped, on the footprint's own corners.
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 5, 5), new ColumnRect(0, 0, 5, 5), shellBound: true,
            2, 2, [new AskedDoor(Side.North)], spawn: true, out _)!;
        await Assert.That(frame.Wall).IsEqualTo(0);

        var world = new VoxelWorld();
        var placed = Monuments(world, new SpawnStructure
        { Frame = frame, FloorY = 64, TeamColor = 11, CapturedWools = ["red"], Shell = HouseStyle.Spawn });

        await Assert.That(placed.Count).IsEqualTo(1);
        await Assert.That(world.GetBlock(placed[0].X, 67, placed[0].Z))
            .IsEqualTo((Blocks.StainedGlass, 14));
        // The pad the team arrives on, at the footprint's centre.
        await Assert.That(world.GetBlock(2, 64, 2)).IsEqualTo((Blocks.Wool, 11));
        // Nothing stands over any of it: the course a wall would occupy is air on every footprint column.
        for (var x = 0; x < 5; x++)
            for (var z = 0; z < 5; z++)
                await Assert.That(world.GetBlock(x, 68, z)).IsEqualTo((Blocks.Air, 0));
    }
}
