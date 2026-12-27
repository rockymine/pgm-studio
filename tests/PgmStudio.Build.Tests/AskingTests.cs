using PgmStudio.Build.Place;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>A tree asked for on flat ground before a block of it is laid.</summary>
public sealed class AskingTests
{
    private static (Space Space, IReadOnlyList<(Piece, BuildStep)> Images) Asked(int ground, params int[] roads)
    {
        var (world, record) = (new VoxelWorld(), new WorldProvenance());
        record.LayRect(-10, -10, 10, 10, 0, 9);
        for (var x = -10; x <= 10; x++)
            for (var z = -10; z <= 10; z++) world.SetBlock(x, 9, z, ground);
        foreach (var x in roads)
            record.Road(new PieceId(PieceKinds.Path, $"lane{x}", 0), [.. Enumerable.Range(-10, 21).Select(z => (x, z))], 9);

        var oak = new PieceId(PieceKinds.Tree, "oak", 0);
        var piece = new Piece(oak, new Placement(new Frame((0, 0)), Height.OnGround, Writes.Yield));
        var step = Commit.Step(record, BuildOperations.Place, oak,
            [(StampParts.Foot, [.. Enumerable.Range(10, 6).Select(y => new LaidBlock(0, y, 0, Blocks.Log, 0))])]);
        return (new Space(record, world), [(piece, step)]);
    }

    [Test]
    public async Task A_tree_by_a_road_is_stopped_and_the_build_keeps_no_trace_of_the_question()
    {
        var (space, images) = Asked(Blocks.Grass, 2);
        var (steps, remarks) = (space.Record.Steps.Count, new List<Finding>());

        var stop = Asking.Stops(space, images, remarks);

        await Assert.That((stop!.Rule, stop.Severity)).IsEqualTo((DressingRules.RoadStandoff, Severity.Decline));
        await Assert.That(stop.SubjectIds).IsEquivalentTo(new[] { "oak" });
        await Assert.That(remarks).IsEmpty();
        await Assert.That(space.Record.Steps.Count).IsEqualTo(steps);
        await Assert.That(space.Record.Pieces.Any(piece => piece.Id.Kind == PieceKinds.Tree)).IsFalse();
        await Assert.That(space.World!.GetBlock(0, 10, 0).Id).IsEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_tree_on_stone_may_be_laid_and_is_remarked_on()
    {
        var (space, images) = Asked(Blocks.Stone);
        var remarks = new List<Finding>();

        await Assert.That(Asking.Stops(space, images, remarks)).IsNull();
        await Assert.That(remarks.Select(remark => (remark.Key, remark.Severity)))
            .IsEquivalentTo([(DressingRules.TreeOnBareGround, (Severity?)Severity.Complaint)]);
    }
}
