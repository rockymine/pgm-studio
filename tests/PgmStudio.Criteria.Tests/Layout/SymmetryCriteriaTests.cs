using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class SymmetryCriteriaTests
{
    [Test]
    public async Task A_hill_on_one_half_only_breaks_the_fold_and_a_mirrored_pair_holds_it()
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        for (var x = -10; x < 10; x++)
            for (var z = -10; z < 10; z++)
                world.SetBlock(x, 0, z, Blocks.Stone);
        record.LayRect(-10, -10, 9, 9, 0, 0);
        foreach (var x in new[] { -8, -7, -6, 5, 6, 7 })
            for (var z = 0; z < 3; z++) world.SetBlock(x, 1, z, Blocks.Stone);
        for (var x = -4; x < -1; x++)
            for (var z = 4; z < 8; z++) world.SetBlock(x, 1, z, Blocks.Stone);
        record.LayRect(-8, 0, 7, 7, 1, 1);
        var frame = new Fold(FoldMode.MirrorX);

        var faults = Failing.Of(new Space(record, world, Mirror: frame), SymmetryCriteria.All);

        await Assert.That(faults.Count).IsEqualTo(1);
        await Assert.That(faults[0].Where.All(block => block.X is >= -4 and < -1)).IsTrue();
    }

    [Test]
    public async Task A_patch_names_the_piece_whose_image_is_missing()
    {
        var (world, record, tower) = (new VoxelWorld(), new WorldProvenance(), new PieceId(PieceKinds.Object, "tower", 0));
        for (var x = -10; x < 10; x++)
            for (var z = -10; z < 10; z++) world.SetBlock(x, 0, z, Blocks.Stone);
        record.LayRect(-10, -10, 9, 9, 0, 0);
        for (var x = 4; x < 7; x++)
            for (var z = 0; z < 3; z++) world.SetBlock(x, 1, z, Blocks.Stone);
        record.LayRect(4, 0, 6, 2, 1, 1, tower);

        var faults = Failing.Of(new Space(record, world, Mirror: new Fold(FoldMode.MirrorX)), SymmetryCriteria.SymmetryHeld);

        await Assert.That(faults.Select(fault => fault.Subject.Piece)).IsEquivalentTo([(PieceId?)tower]);
        await Assert.That(faults[0].Where.All(block => block.X is >= 4 and < 7)).IsTrue();
    }

    [Test]
    [Arguments(20, 0)]
    [Arguments(2, 1)]
    public async Task What_carries_the_observer_stand_needs_no_image_off_the_ground_alone(int course, int faults)
    {
        var (world, record, deck) = (new VoxelWorld(), new WorldProvenance(), new PieceId(PieceKinds.Object, "deck", 0));
        for (var x = -10; x < 10; x++)
            for (var z = -10; z < 10; z++) world.SetBlock(x, 0, z, Blocks.Stone);
        record.LayRect(-10, -10, 9, 9, 0, 0);
        for (var x = 4; x < 7; x++)
            for (var z = 0; z < 3; z++)
                for (var y = course - 1; y <= course; y++) world.SetBlock(x, y, z, Blocks.Stone);
        record.LayRect(4, 0, 6, 2, course - 1, course, deck);
        var stand = new PieceId(PieceKinds.Observer, PieceKinds.Observer, 0);
        record.List(new Piece(stand, new Placement(new Frame((5, 1)), new Height.Absolute(course + 1))));
        record.LayRect(5, 1, 5, 1, course + 1, course + 1, stand);
        world.SetBlock(5, course + 1, 1, Blocks.Bedrock);

        await Assert.That(Failing.Of(new Space(record, world, Mirror: new Fold(FoldMode.MirrorX)), SymmetryCriteria.SymmetryHeld).Count).IsEqualTo(faults);
    }

    [Test]
    [Arguments(PieceKinds.Destroyable, -32, 0)]
    [Arguments(PieceKinds.Destroyable, -31, 2)]
    [Arguments(PieceKinds.WoolMonument, -31, 2)]
    [Arguments(PieceKinds.ScoreBox, -31, 2)]
    public async Task A_goal_one_block_off_its_partners_image_breaks_the_fold(string kind, int partner, int faults)
    {
        var record = new WorldProvenance();
        record.LayRect(31, 10, 31, 10, 5, 7, new PieceId(kind, "red", 0));
        record.LayRect(partner, 10, partner, 10, 5, 7, new PieceId(kind, "blue", 0));

        await Assert.That(Failing.Of(new Space(record, Mirror: new Fold(FoldMode.MirrorX)), SymmetryCriteria.GoalMirrored).Count).IsEqualTo(faults);
        await Assert.That(Failing.Of(new Space(record), SymmetryCriteria.GoalMirrored)).IsEmpty();
    }

    [Test]
    [Arguments(-3, 3, false)]
    [Arguments(-4, 3, true)]
    public async Task A_pad_in_the_middle_is_its_own_image_with_an_even_side_only(int low, int high, bool holds)
    {
        var record = new WorldProvenance();
        record.LayRect(low, low, high, high, 5, 5, new PieceId(PieceKinds.ControlPoint, "middle", 0));

        await Assert.That(Failing.Of(new Space(record, Mirror: new Fold(FoldMode.Rot180)), SymmetryCriteria.GoalMirrored).Count).IsEqualTo(holds ? 0 : 1);
    }

    [Test]
    [Arguments(0, 0)]
    [Arguments(2, 1)]
    public async Task A_flag_beside_the_middle_needs_no_copy(int x, int faults)
    {
        var record = new WorldProvenance();
        record.LayRect(x, -1, x, -1, 5, 6, new PieceId(PieceKinds.FlagPost, "middle", 0));

        await Assert.That(Failing.Of(new Space(record, Mirror: new Fold(FoldMode.Rot180)), SymmetryCriteria.GoalMirrored).Count).IsEqualTo(faults);
    }
}
