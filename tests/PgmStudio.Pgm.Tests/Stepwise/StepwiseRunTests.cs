using PgmStudio.Domain;
using PgmStudio.Pgm.Stepwise;

namespace PgmStudio.Pgm.Tests.Stepwise;

/// <summary>A run of steps: each step's blocks kept after it, the record in step order, and a run stopped after a
/// named step ending there.</summary>
public sealed class StepwiseRunTests
{
    private static GroundStep Course(string name, int y) => new(name, (_, _, writer) => writer.Place(0, y, 0, GroundVolume.Stone));

    [Test]
    public async Task A_run_stopped_after_a_step_ends_there_and_so_does_its_record()
    {
        var ground = StepwiseGround.Run(StepwiseBoards.Whole(), [Course("one", 1), Course("two", 2), Course("three", 3)], stopAfter: "two");

        await Assert.That(ground.Steps.Select(step => step.Name).ToList()).IsEquivalentTo(new[] { "one", "two" });
        await Assert.That(ground.Record!.Entries.Select(entry => entry.Name).ToList()).IsEquivalentTo(new[] { "one", "two" });
        await Assert.That(ground.BlockAt(ground.Steps[^1], 0, 3, 0)).IsEqualTo((0, 0));
        await Assert.That(ground.BlockAt(ground.Steps[^1], 0, 2, 0)).IsEqualTo(GroundVolume.Stone);
    }

    [Test]
    public async Task Each_step_s_blocks_are_the_volume_as_that_step_left_it()
    {
        var ground = StepwiseGround.Run(StepwiseBoards.Whole(), [Course("one", 1), Course("two", 2)]);

        await Assert.That(ground.BlockAt(ground.Steps[0], 0, 2, 0)).IsEqualTo((0, 0));
        await Assert.That(ground.BlockAt(ground.Steps[1], 0, 2, 0)).IsEqualTo(GroundVolume.Stone);
        await Assert.That(ground.Steps.All(step => step.LaysGround)).IsTrue();
    }

    [Test]
    public async Task A_stop_no_step_has_and_two_steps_of_one_name_are_refused()
    {
        await Assert.That(() => StepwiseGround.Run(StepwiseBoards.Whole(), [Course("one", 1)], stopAfter: "two"))
            .Throws<ArgumentException>();
        await Assert.That(() => StepwiseGround.Run(StepwiseBoards.Whole(), [Course("one", 1), Course("one", 2)]))
            .Throws<ArgumentException>();
    }
}
