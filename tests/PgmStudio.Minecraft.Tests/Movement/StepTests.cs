using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Minecraft.Tests.Movement;

/// <summary>A step is the least difference to any top beside it and reads as one kind, and the edges a measure walks
/// are each named once.</summary>
public sealed class StepTests
{
    [Test]
    [Arguments(10, new[] { 11 }, 1, true)]
    [Arguments(10, new[] { 8 }, 2, false)]
    [Arguments(10, new[] { 3, 10, 20 }, 0, true)]
    [Arguments(10, new[] { 14, 6 }, 4, false)]
    public async Task A_step_is_the_nearest_top_beside_and_one_block_is_walked(int from, int[] beside, int step, bool walked)
    {
        await Assert.That(Step.Of(from, beside)).IsEqualTo(step);
        await Assert.That(Step.IsWalked(Step.Of(from, beside))).IsEqualTo(walked);
    }

    [Test]
    [Arguments(0, StepKind.Walk, "walk")]
    [Arguments(1, StepKind.Walk, "walk")]
    [Arguments(-1, StepKind.Walk, "walk")]
    [Arguments(-2, StepKind.Drop, "drop")]
    [Arguments(-3, StepKind.Drop, "drop")]
    [Arguments(-4, StepKind.Fall, "fall")]
    [Arguments(2, StepKind.Climb, "climb")]
    [Arguments(3, StepKind.Climb, "climb")]
    public async Task A_signed_step_has_one_kind_and_one_word(int rise, StepKind kind, string word)
    {
        await Assert.That(Step.KindOf(rise)).IsEqualTo(kind);
        await Assert.That(Step.Word(rise)).IsEqualTo(word);
    }

    [Test]
    public async Task The_edges_leaving_a_set_are_its_outside_neighbours()
    {
        var square = new HashSet<Column> { new(0, 0), new(1, 0), new(0, 1), new(1, 1) };
        var edges = BlockEdge.Leaving(square, square.Contains).ToList();

        await Assert.That(edges.Count).IsEqualTo(8);
        await Assert.That(edges.All(edge => square.Contains(edge.Inside) && !square.Contains(edge.Outside))).IsTrue();
    }

    [Test]
    public async Task A_seam_between_two_owners_is_named_once_per_edge()
    {
        string? Owner(Column column) => column.Z is < 0 or > 1 || column.X is < 0 or > 3 ? null : column.X < 2 ? "west" : "east";
        var columns = Enumerable.Range(0, 4).SelectMany(x => Enumerable.Range(0, 2).Select(z => new Column(x, z)));

        var seams = BlockEdge.Seams(columns, Owner).ToList();

        await Assert.That(seams.Count).IsEqualTo(2);
        await Assert.That(seams.All(edge => edge.Inside.X == 1 && edge.Outside.X == 2)).IsTrue();
    }

    [Test]
    public async Task A_step_across_an_edge_needs_a_top_on_both_sides()
    {
        var tops = new Dictionary<Column, int> { [(0, 0)] = 10, [(1, 0)] = 13 };

        await Assert.That(Step.Across(new BlockEdge(new(0, 0), new(1, 0)), tops)).IsEqualTo(3);
        await Assert.That(Step.Across(new BlockEdge(new(0, 0), new(0, 1)), tops)).IsNull();
    }
}
