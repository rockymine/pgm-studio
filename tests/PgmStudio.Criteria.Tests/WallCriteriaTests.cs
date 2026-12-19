using PgmStudio.Minecraft.Movement;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class WallCriteriaTests
{
    [Test]
    public async Task A_wall_with_ground_past_its_end_is_rounded_and_one_ending_at_the_void_is_not()
    {
        var rounded = new StampId(ThingKinds.Wall, "rounded", 0);
        var closed = new StampId(ThingKinds.Wall, "closed", 0);
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, 9, 9, 0, 9);
        record.ClaimRect(2, 4, 6, 4, 10, 13, rounded);
        record.ClaimRect(20, 0, 24, 9, 0, 9);
        record.ClaimRect(20, 4, 24, 4, 10, 13, closed);
        var places = new HashSet<WalkPlace>(Enumerable.Range(0, 10).SelectMany(x => Enumerable.Range(0, 10).Select(z => new WalkPlace(x, z, 10)))
            .Concat(Enumerable.Range(20, 5).SelectMany(x => Enumerable.Range(0, 10).Select(z => new WalkPlace(x, z, 10))))
            .Where(place => place.Z != 4 || place.X is < 2 or (> 6 and < 20)));

        var faults = WallCriteria.Judge(record, new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-1, -1, 27, 12)));

        await Assert.That(faults.Where(fault => fault.Criterion == WallCriteria.WallNotRounded).Select(fault => fault.Subject))
            .IsEquivalentTo([rounded.ToString()]);
    }

    [Test]
    public async Task A_wall_against_a_wool_room_fails()
    {
        var wall = new StampId(ThingKinds.Wall, "against", 0);
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, 4, 4, 10, 13, new StampId(ThingKinds.WoolRoom, "red", 0));
        record.ClaimRect(5, 0, 5, 4, 10, 13, wall);

        var faults = WallCriteria.Judge(record, new WalkGround(new HashSet<WalkPlace>(), new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(-1, -1, 7, 6)));

        await Assert.That(faults.Select(fault => (fault.Criterion, fault.Subject))).IsEquivalentTo([(WallCriteria.WallApartFromWoolRoom, wall.ToString())]);
    }
}
