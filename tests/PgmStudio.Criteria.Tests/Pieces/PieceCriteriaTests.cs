using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Intent;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class PieceCriteriaTests
{
    private static readonly PieceId Lintel = new(PieceKinds.Shape, "arch-lintel", 0);
    private static readonly PieceId Stair = new(PieceKinds.Object, "obelisk", 0);
    private static readonly PieceId Crown = new(PieceKinds.Tree, "oak", 0);

    private static (VoxelWorld World, WorldProvenance Record) Ground()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(-5, 0, 5, 0, 0, 3);
        for (var x = -5; x <= 5; x++)
            for (var y = 0; y <= 3; y++) world.SetBlock(x, y, 0, Blocks.Stone);
        return (world, record);
    }

    private static void Lay(VoxelWorld world, WorldProvenance record, int x, int y, PieceId owner)
    {
        record.LayRect(x, 0, x, 0, y, y, owner);
        world.SetBlock(x, y, 0, Blocks.Stone);
    }

    [Test]
    public async Task A_lintel_resting_on_a_tree_floats_and_a_stair_beside_the_ground_meets_it_only_at_an_edge()
    {
        var (world, record) = Ground();
        Lay(world, record, 0, 7, Lintel);
        Lay(world, record, 0, 6, Crown);
        Lay(world, record, 6, 4, Stair);
        Lay(world, record, -1, 4, Stair);

        var faults = Failing.Of(new Space(record, world), PieceCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject.ToString())))
            .IsEquivalentTo([(PieceCriteria.PieceHeld, Lintel.ToString()), (PieceCriteria.PieceMeetsByFace, Stair.ToString())]);
    }

    [Test]
    [Arguments(PieceKinds.Observer, 0)]
    [Arguments(PieceKinds.Chest, 1)]
    public async Task An_object_in_the_air_needs_no_hold_where_it_carries_the_observer_stand(string carried, int faults)
    {
        var (world, record) = Ground();
        Lay(world, record, 0, 20, Stair);
        var stand = new PieceId(carried, carried, 0);
        record.List(new Piece(stand, new Placement(default, new Height.Absolute(21))));
        Lay(world, record, 0, 21, stand);

        await Assert.That(Failing.Of(new Space(record, world), PieceCriteria.PieceHeld).Count).IsEqualTo(faults);
    }

    [Test]
    [Arguments(Blocks.Water, 0)]
    [Arguments(Blocks.Air, 1)]
    public async Task A_placed_object_lying_on_water_is_held(int under, int faults)
    {
        var (world, record) = Ground();
        world.SetBlock(20, 5, 0, under);
        Lay(world, record, 20, 6, Stair);

        await Assert.That(Failing.Of(new Space(record, world), PieceCriteria.PieceHeld).Count).IsEqualTo(faults);
    }

    [Test]
    public async Task A_drawn_shape_lying_on_water_still_floats()
    {
        var (world, record) = Ground();
        world.SetBlock(20, 5, 0, Blocks.Water);
        Lay(world, record, 20, 6, Lintel);

        await Assert.That(Failing.Of(new Space(record, world), PieceCriteria.PieceHeld).Count).IsEqualTo(1);
    }
    [Test]
    [Arguments(21.5, 0)]
    [Arguments(0.5, 1)]
    public async Task A_floating_island_is_held_where_a_player_stands_on_it(double spawnAt, int faults)
    {
        var (world, record) = Ground();
        for (var x = 20; x <= 22; x++) Lay(world, record, x, 20, Lintel);
        var places = new HashSet<WalkPlace>();
        for (var x = -5; x <= 5; x++) places.Add(new WalkPlace(x, 0, 4));
        for (var x = 20; x <= 22; x++) places.Add(new WalkPlace(x, 0, 21));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-5, 0, 28, 1));
        var spawn = new Pt(spawnAt, spawnAt > 10 ? 21 : 4, 0.5);
        var intent = new MapIntent { Spawns = [new SpawnIntent { Team = "red", X = spawn.X, Z = spawn.Z, Height = new PgmStudio.World.Height.Absolute((int)spawn.Y) }] };

        var space = new Space(record, world, Ground: ground, Standing: Standing.Stated(intent));

        await Assert.That(Failing.Of(space, PieceCriteria.PieceHeld).Count).IsEqualTo(faults);
    }

}

public sealed class PieceTopReachedTests
{
    private static readonly PieceId Plateau = new(PieceKinds.Shape, "plateau", 0);
    private static readonly PieceId Ledge = new(PieceKinds.Shape, "ledge", 0);
    private static readonly PieceId Isle = new(PieceKinds.Shape, "isle", 0);

    [Test]
    public async Task A_ledge_only_pillaring_reaches_fails_and_the_plateau_and_an_island_across_the_void_do_not()
    {
        var record = new WorldProvenance();
        record.LayRect(-5, -5, 5, 5, 0, 9, Plateau);
        record.LayRect(6, 0, 8, 2, 0, 19, Ledge);
        record.LayRect(20, 0, 22, 2, 0, 19, Isle);
        var places = new HashSet<WalkPlace>();
        for (var x = -5; x <= 5; x++)
            for (var z = -5; z <= 5; z++) places.Add(new WalkPlace(x, z, 10));
        foreach (var minX in new[] { 6, 20 })
            for (var x = minX; x <= minX + 2; x++)
                for (var z = 0; z <= 2; z++) places.Add(new WalkPlace(x, z, 20));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-5, -5, 28, 11));
        var intent = new MapIntent { Spawns = [new SpawnIntent { Team = "red", X = 0.5, Z = 0.5, Height = new Height.Absolute(10) }] };

        var faults = Failing.Of(new Space(record, Ground: ground, Standing: Standing.Stated(intent)), PieceCriteria.PieceTopReached);

        await Assert.That(faults.Select(fault => fault.Subject.ToString())).IsEquivalentTo([Ledge.ToString()]);
    }

}
