using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class HouseCriteriaTests
{
    private static readonly PieceId Raised = new(PieceKinds.House, "raised", 0);
    private static readonly PieceId Level = new(PieceKinds.House, "level", 0);

    private static void House(VoxelWorld world, WorldProvenance record, int minX, int floor, PieceId owner)
    {
        record.LayRect(minX, 0, minX + 2, 2, floor, floor, owner, StampParts.House);
        record.LayRect(minX, 0, minX + 2, 2, floor + 4, floor + 4, owner, StampParts.House);
        for (var x = minX; x <= minX + 2; x++)
            for (var z = 0; z <= 2; z++)
            {
                world.SetBlock(x, floor, z, Blocks.Planks);
                world.SetBlock(x, floor + 4, z, Blocks.Planks);
            }
    }

    [Test]
    public async Task A_house_raised_a_block_over_the_ground_shows_its_floor_and_one_nobody_walks_into_is_not_entered()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        for (var x = -4; x <= 14; x++)
            for (var z = -2; z <= 4; z++)
                for (var y = 0; y <= 9; y++) world.SetBlock(x, y, z, Blocks.Stone);
        record.LayRect(-4, -2, 14, 4, 0, 9);
        House(world, record, 0, 10, Raised);
        for (var x = 8; x <= 14; x++)
            for (var z = -2; z <= 4; z++) world.SetBlock(x, 10, z, Blocks.Stone);
        House(world, record, 10, 10, Level);
        var places = new HashSet<WalkPlace>();
        foreach (var minX in new[] { 0, 10 })
            for (var x = minX; x <= minX + 2; x++)
                for (var z = 0; z <= 2; z++) places.Add(new WalkPlace(x, z, 11));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-4, -2, 19, 7),
            Clear: places.ToDictionary(place => place, _ => 3));
        var intent = new MapIntent { Spawns = [new SpawnIntent { Team = "red", Point = new Pt(11.5, 11, 1.5) }] };

        var faults = Failing.Of(new Space(record, world, ground, Standing: Standing.Stated(intent)), HouseCriteria.All);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject.ToString()))).IsEquivalentTo(
            [(HouseCriteria.HouseEntered, Raised.ToString()), (HouseCriteria.HouseFloorHidden, Raised.ToString())]);
    }

    [Test]
    [Arguments(Blocks.Cobblestone, Blocks.Stone, false)]
    [Arguments(Blocks.Cobblestone, Blocks.Dirt, true)]
    [Arguments(Blocks.Planks, Blocks.Dirt, true)]
    public async Task A_house_of_the_grounds_blocks_does_not_stand_out_and_planks_on_dirt_do(int wall, int ground, bool met)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(-2, -2, 4, 4, 0, 9);
        foreach (var cell in ColumnRect.FromSize(-2, -2, 7, 7).Cells()) world.SetBlock(cell.X, 9, cell.Z, ground);
        record.LayRect(0, 0, 2, 2, 10, 12, Level, StampParts.House);
        foreach (var cell in ColumnRect.FromSize(0, 0, 3, 3).Cells())
            for (var y = 10; y <= 12; y++) world.SetBlock(cell.X, y, cell.Z, wall);

        await Assert.That(CriteriaCatalogue.Judge(new Space(record, world), HouseCriteria.HouseStandsOut).Single().Met).IsEqualTo(met);
    }
}
