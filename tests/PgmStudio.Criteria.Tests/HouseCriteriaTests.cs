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
    private static readonly StampId Raised = new(ThingKinds.House, "raised", 0);
    private static readonly StampId Level = new(ThingKinds.House, "level", 0);

    private static void House(VoxelWorld world, WorldProvenance record, int minX, int floor, StampId owner)
    {
        record.ClaimRect(minX, 0, minX + 2, 2, floor, floor, owner);
        record.ClaimRect(minX, 0, minX + 2, 2, floor + 4, floor + 4, owner);
        for (var x = minX; x <= minX + 2; x++)
            for (var z = 0; z <= 2; z++)
            {
                world.SetBlock(x, floor, z, Blocks.Stone);
                world.SetBlock(x, floor + 4, z, Blocks.Stone);
            }
    }

    [Test]
    public async Task A_house_raised_a_block_over_the_ground_shows_its_floor_and_one_nobody_walks_into_is_not_entered()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        for (var x = -4; x <= 14; x++)
            for (var z = -2; z <= 4; z++)
                for (var y = 0; y <= 9; y++) world.SetBlock(x, y, z, Blocks.Stone);
        record.ClaimRect(-4, -2, 14, 4, 0, 9);
        House(world, record, 0, 10, Raised);
        for (var x = 8; x <= 14; x++)
            for (var z = -2; z <= 4; z++) world.SetBlock(x, 10, z, Blocks.Stone);
        House(world, record, 10, 10, Level);
        var places = new HashSet<WalkPlace>();
        foreach (var minX in new[] { 0, 10 })
            for (var x = minX; x <= minX + 2; x++)
                for (var z = 0; z <= 2; z++) places.Add(new WalkPlace(x, z, 11));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), new CellRect(-4, -2, 19, 7),
            Clear: places.ToDictionary(place => place, _ => 3));
        var walked = places.Where(place => place.X >= 10).ToHashSet();

        var faults = HouseCriteria.Judge(world, record, ground, walked);

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject))).IsEquivalentTo(
            [(HouseCriteria.HouseEntered, Raised.ToString()), (HouseCriteria.HouseFloorHidden, Raised.ToString())]);
    }

    [Test]
    public async Task A_house_whose_ground_rises_to_its_windows_is_sunk_and_one_banked_a_course_is_not()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        var sunk = new StampId(ThingKinds.House, "sunk", 0);
        record.ClaimRect(-4, -2, 4, 4, 0, 12);
        record.ClaimRect(8, -2, 16, 4, 0, 10);
        House(world, record, 0, 9, sunk);
        House(world, record, 12, 9, Level);
        var places = new HashSet<WalkPlace>();
        foreach (var minX in new[] { 0, 12 })
            for (var x = minX; x <= minX + 2; x++)
                for (var z = 0; z <= 2; z++) places.Add(new WalkPlace(x, z, 10));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), new CellRect(-4, -2, 21, 7),
            Clear: places.ToDictionary(place => place, _ => 3));

        var faults = HouseCriteria.Judge(world, record, ground, places)
            .Where(fault => fault.Criterion == HouseCriteria.HouseStoreyAboveGround).ToList();

        await Assert.That(faults.Select(fault => fault.Subject)).IsEquivalentTo([sunk.ToString()]);
        await Assert.That(faults[0].Blocks.Count).IsEqualTo(12);
    }
}
