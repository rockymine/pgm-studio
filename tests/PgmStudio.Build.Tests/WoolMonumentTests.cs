using fNbt;
using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The monuments of a spawn on the seats its room has, over a floor at 64: a bedrock pedestal, the open
/// wool cell, a cap of stained glass and a sign toward the room.</summary>
public sealed class WoolMonumentTests
{
    // Stands a monument on a seat for each wool, and answers their wool cells.
    private static List<(int X, int Y, int Z)> Monuments(VoxelWorld world, RoomFrame frame, string[] wools, IReadOnlyList<MonumentSlot>? seats = null)
    {
        var held = (seats ?? RoomFrames.Interior(frame, null, null, out _).Monuments).Zip(wools).ToList();
        foreach (var (seat, wool) in held)
            Placer.Place(world, new WorldProvenance(), StructureRecipes.WoolMonument(new(wool)),
                new Placement(new Frame((seat.X, seat.Z), seat.Wall.NorthOnto()), new Height.Absolute(65)), new PieceId(PieceKinds.WoolMonument, wool, 0));
        return [.. held.Select(at => (at.First.X, 66, at.First.Z))];
    }

    private static RoomFrame Baseline() => RoomFrames.Resolve(new ColumnRect(-5, -5, 5, 5), new ColumnRect(-4, -4, 4, 4), shellBound: true, 0, 0, [new AskedDoor(Side.North)], spawn: true, out _)!;

    [Test]
    public async Task One_wool_places_a_single_monument_at_a_door_wall_corner()
    {
        var w = new VoxelWorld();
        var placed = Monuments(w, Baseline(), ["red"]);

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
        var placed = Monuments(w, Baseline(), ["red"], seats);

        await Assert.That((placed.Single().X, placed.Single().Z)).IsEqualTo((2, -1));
        await Assert.That(w.GetBlock(1, 65, -1).Id).IsEqualTo(Blocks.WallSign).Because("the sign hangs toward the room's centre");
    }

    [Test]
    public async Task Sign_faces_the_room_and_reads_place_the_colour_wool_here()
    {
        var w = new VoxelWorld();
        var placed = Monuments(w, Baseline(), ["light_blue"]);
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
        var placed = Monuments(w, Baseline(), ["red", "green", "yellow"]);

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
        var placed = Monuments(w, frame, ["red", "green", "yellow", "orange", "cyan", "purple", "lime"]);

        await Assert.That(placed.Count).IsEqualTo(6);
        // Every seat hugs a wall row of the interior [2,6): z ∈ {2,5}.
        await Assert.That(placed.All(p => p.Z is 2 or 5)).IsTrue();
        await Assert.That(placed.Select(p => (p.X, p.Z)).Distinct().Count()).IsEqualTo(6);
    }

    [Test]
    public async Task A_room_with_no_walls_keeps_its_monuments_and_gets_no_building()
    {
        // A 5×5 footprint holds seats but no walls.
        var frame = RoomFrames.Resolve(new ColumnRect(0, 0, 5, 5), new ColumnRect(0, 0, 5, 5), shellBound: true,
            2, 2, [new AskedDoor(Side.North)], spawn: true, out _)!;
        await Assert.That(frame.Wall).IsEqualTo(0);

        var world = new VoxelWorld();
        SpawnStructureStamper.StampShell(world, new SpawnStructure { Frame = frame, FloorY = 64, TeamColor = 11 }, new WorldProvenance(), new PieceId(PieceKinds.Spawn, "red", 0));
        var placed = Monuments(world, frame, ["red"]);

        await Assert.That(placed.Count).IsEqualTo(1);
        await Assert.That(world.GetBlock(placed[0].X, 67, placed[0].Z))
            .IsEqualTo((Blocks.StainedGlass, 14));
        // Nothing stands over any of it: the course a wall would occupy is air on every footprint column.
        for (var x = 0; x < 5; x++)
            for (var z = 0; z < 5; z++)
                await Assert.That(world.GetBlock(x, 68, z)).IsEqualTo((Blocks.Air, 0));
    }
}
