using PgmStudio.Geom;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

/// <summary>A one-column tree on flat ground, measured to what stands beside it.</summary>
public sealed class DistanceAcrossTests
{
    private static readonly PieceId Tree = new(PieceKinds.Tree, "oak", 0);
    private static readonly PieceId Beam = new(PieceKinds.Enclosure, "beam", 0);
    private static readonly PieceId Hut = new(PieceKinds.House, "hut", 0);

    [Test]
    public async Task The_distance_across_counts_a_diagonal_step_as_one_and_ends_at_the_limit_asked()
    {
        var record = SpaceFixtures.Record();
        record.LayRect(4, 4, 6, 6, 10, 13, Hut);
        record.Lay(0, 0, 10, 16, Tree);
        var space = new Space(record);

        await Assert.That(Distance.Across(space, Tree, PieceKinds.House, 4)).IsEqualTo(new Nearest(4, new Column(4, 4), Hut));
        await Assert.That(Distance.Across(space, Tree, PieceKinds.House, 3)).IsNull();
        await Assert.That(Distance.Across(space, Tree, PieceKinds.Boulder, 20)).IsNull();
    }

    [Test]
    public async Task What_floats_over_a_thing_or_lies_covered_under_its_foot_is_no_distance_across_from_it()
    {
        var record = SpaceFixtures.Record();
        record.LayRect(1, 0, 2, 0, 40, 42, Hut);
        record.LayRect(-2, 0, -1, 0, 3, 5, Beam);
        record.Lay(0, 0, 10, 16, Tree);
        var space = new Space(record);

        await Assert.That(Distance.Across(space, Tree, PieceKinds.House, 5)).IsNull().Because("the house floats over the crown");
        await Assert.That(Distance.Across(space, Tree, Beam.Kind, 5)).IsNull().Because("ground covers the slab");
    }

    [Test]
    public async Task A_region_is_reached_across_the_plan_and_names_no_piece()
    {
        var record = SpaceFixtures.Record();
        record.Lay(0, 0, 10, 16, Tree);
        var space = new Space(record, Regions: new Dictionary<string, Columns> { [PlayRegions.Goal] = Columns.Of([new Column(0, -3)]) });

        await Assert.That(Distance.Across(space, Tree, PlayRegions.Goal, 9)).IsEqualTo(new Nearest(3, new Column(0, -3), null));
        await Assert.That(Distance.Across(space, Tree, PlayRegions.SpawnGround, 9)).IsNull();
    }

    [Test]
    public async Task Two_things_touch_by_a_shared_face_and_not_by_a_corner()
    {
        var (second, third) = (Tree with { Unit = "ash" }, Tree with { Unit = "elm" });
        var record = SpaceFixtures.Record();
        record.Lay(0, 0, 10, 16, Tree);
        record.Lay(1, 0, 14, 20, second);
        record.Lay(2, 1, 10, 20, third);
        var space = new Space(record);

        await Assert.That(Distance.Touching(space, Tree, PieceKinds.Tree)).IsEqualTo((second, (1, 14, 0)));
        await Assert.That(Distance.Touching(space, third, PieceKinds.Tree)).IsNull();
    }

    [Test]
    public async Task A_candidate_that_wants_a_standing_block_touches_the_piece_that_holds_it()
    {
        var wanted = Tree with { Unit = "ash" };
        var record = SpaceFixtures.Record();
        record.Lay(0, 0, 10, 16, Tree);
        var step = new BuildStep(BuildStages.Populate, BuildOperations.Place, wanted)
            { Laid = [new StepPart(null, RecordFixtures.Courses([(0, 0)], 10, 16))] };
        var standing = record.With([(new Piece(wanted, new Placement(new Frame((0, 0)), Height.OnGround)), step)]);

        await Assert.That(Distance.Touching(new Space(standing), wanted, PieceKinds.Tree)).IsEqualTo((Tree, (0, 10, 0)));
    }
}
