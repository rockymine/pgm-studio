using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class StartCriteriaTests
{
    private static Space Field(params Pt[] starts)
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, 40, 4, 0, 9);
        record.LayRect(60, 0, 80, 4, 0, 9);
        var places = new HashSet<WalkPlace>(
            Enumerable.Range(0, 41).Concat(Enumerable.Range(60, 21)).SelectMany(x => Enumerable.Range(0, 5).Select(z => new WalkPlace(x, z, 10))));
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 81, 5),
            Clear: places.ToDictionary(place => place, _ => 3));
        var intent = new MapIntent { Starts = [.. starts.Select(point => new StartIntent { X = point.X, Z = point.Z, Height = new PgmStudio.World.Height.Absolute((int)point.Y) })] };
        return new Space(record, Ground: ground, Standing: Standing.Stated(intent));
    }

    private static IEnumerable<string> Failed(Space space, Criterion criterion) =>
        Failing.Of(space, SpawnCriteria.All).Where(fault => fault.Criterion == criterion).Select(fault => fault.Subject.Piece!.Value.Unit);

    [Test]
    public async Task A_start_above_the_ground_is_not_stood_at()
    {
        var space = Field(new Pt(2.5, 10, 2.5), new Pt(30.5, 12, 2.5));

        await Assert.That(Failed(space, SpawnCriteria.StartStoodAt)).IsEquivalentTo(["1"]);
    }

    [Test]
    public async Task A_start_that_walks_to_fewer_than_half_of_the_others_is_named()
    {
        var space = Field(new Pt(2.5, 10, 2.5), new Pt(20.5, 10, 2.5), new Pt(38.5, 10, 2.5), new Pt(70.5, 10, 2.5));

        await Assert.That(Failed(space, SpawnCriteria.StartLeadsToOthers)).IsEquivalentTo(["3"]);
    }

    [Test]
    [Arguments(11, true)]
    [Arguments(12, false)]
    public async Task Two_starts_closer_than_twelve_blocks_are_both_named(int apart, bool named)
    {
        var space = Field(new Pt(2.5, 10, 2.5), new Pt(2.5 + apart, 10, 2.5));

        await Assert.That(Failed(space, SpawnCriteria.StartApartFromStart)).IsEquivalentTo(named ? new[] { "0", "1" } : []);
    }

    [Test]
    public async Task A_start_on_the_floor_above_is_apart_by_its_height()
    {
        var space = Field(new Pt(2.5, 10, 2.5), new Pt(2.5, 22, 2.5));

        await Assert.That(Failed(space, SpawnCriteria.StartApartFromStart)).IsEmpty();
    }
}
