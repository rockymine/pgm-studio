using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Compose;
using PgmStudio.Pgm.Evaluate.Terms;

namespace PgmStudio.Pgm.Tests.Compose;

public sealed class BoxHopsTests
{
    [Test]
    public async Task A_bridged_pair_further_apart_than_the_band_is_a_void_hop()
    {
        var plan = BoardModel.Parse("""
            {"plan":2,"globals":{"cell":1,"symmetry":"none"},
             "pieces":[{"id":"a","role":"piece","rect":[0,0,10,10]},{"id":"b","role":"piece","rect":[35,0,10,10]}],
             "zones":[{"id":"z","rect":[0,0,45,10]}]}
            """)!;
        var violation = BoxHops.Violation(plan, new GapHopBand());
        await Assert.That(violation).IsNotNull();
        await Assert.That(violation!.RuleId).IsEqualTo("G5");
        await Assert.That(violation.Subjects).IsEquivalentTo(["a", "b"]);
    }

    [Test]
    public async Task A_bridged_pair_inside_the_band_passes()
    {
        var plan = BoardModel.Parse("""
            {"plan":2,"globals":{"cell":1,"symmetry":"none"},
             "pieces":[{"id":"a","role":"piece","rect":[0,0,10,10]},{"id":"b","role":"piece","rect":[25,0,10,10]}],
             "zones":[{"id":"z","rect":[0,0,35,10]}]}
            """)!;
        await Assert.That(BoxHops.Violation(plan, new GapHopBand())).IsNull();
    }

    /// <summary>Every board the composer hands over passes the gate it was accepted by, read again off its
    /// stages.</summary>
    [Test]
    public async Task A_composed_board_passes_its_own_gate()
    {
        foreach (var players in new[] { 6, 16, 30 })
        {
            var stages = Composer.ComposeStages(new ComposeRequest(players, 2, "rot_180", 3, 5));
            await Assert.That(Composer.Gate(stages.Plan, stages.Unit, stages.Envelope.Cell)).IsNull();
        }
    }
}
