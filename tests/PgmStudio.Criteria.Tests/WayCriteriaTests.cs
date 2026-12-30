using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>The ways between spawns and goals are judged by their width and the blocks placed at one place.</summary>
public sealed class WayCriteriaTests
{
    private const int Floor = 9;

    private static readonly PieceId Monument = new(PieceKinds.Destroyable, "destroyable-blue", 0);

    // A strip 6 wide and 61 long with red's spawn at one end and blue's spawn and monument near the other.
    private static Space Strip(Func<Column, bool> open, Func<Column, int>? height = null)
    {
        var places = (from x in Enumerable.Range(0, 61)
                      from z in Enumerable.Range(0, 6)
                      let cell = new Column(x, z)
                      where open(cell)
                      select new WalkPlace(x, z, height?.Invoke(cell) ?? Floor)).ToHashSet();
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(0, 0, 61, 6));
        var record = new WorldProvenance();
        record.Lay([(60, 3)], Floor + 1, Floor + 2, Monument, StampParts.Body);
        var intent = new MapIntent
        {
            Spawns =
            [
                new SpawnIntent { Team = "red", X = 0.5, Z = 3.5, Height = new Height.Absolute(Floor), Stamp = new PieceId(PieceKinds.Spawn, "red", 0) },
                new SpawnIntent { Team = "blue", X = 50.5, Z = 3.5, Height = new Height.Absolute(Floor), Stamp = new PieceId(PieceKinds.Spawn, "blue", 0) },
            ],
            Destroyables = [new DestroyableIntent { Owner = "blue", Stamp = Monument }],
        };
        return new Space(record, new VoxelWorld(), ground, Standing: Standing.Stated(intent));
    }

    private static List<Judgement> Failed(Space space, Criterion criterion) => [.. Judge.Ask(space, criterion).Where(judgement => !judgement.Met)];

    [Test]
    public async Task A_way_through_an_opening_one_block_wide_is_too_narrow()
    {
        var wide = Failed(Strip(_ => true), WayCriteria.WayWideEnough);
        var necked = Failed(Strip(cell => cell.X != 30 || cell.Z == 3), WayCriteria.WayWideEnough);

        await Assert.That(wide).IsEmpty();
        await Assert.That(necked.Count).IsEqualTo(1);
        await Assert.That(necked[0].Says).Contains("1 wide");
    }

    [Test]
    public async Task A_wall_five_high_across_the_way_asks_too_many_blocks_at_one_place()
    {
        var low = Failed(Strip(_ => true, cell => cell.X == 30 ? Floor + 3 : Floor), WayCriteria.WayClimbsLittle);
        var high = Failed(Strip(_ => true, cell => cell.X == 30 ? Floor + 6 : Floor), WayCriteria.WayClimbsLittle);

        await Assert.That(low).IsEmpty();
        await Assert.That(high.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_way_through_a_place_the_map_has_none_of_is_not_judged()
    {
        var space = Strip(cell => cell.X != 30 || cell.Z == 3);
        var asked = WayQuestion.Studio with { Via = ["hill"] };

        await Assert.That(asked.Widths(space, new Subject(Monument, StampParts.Body), null, 3)).IsEmpty();
    }
}
