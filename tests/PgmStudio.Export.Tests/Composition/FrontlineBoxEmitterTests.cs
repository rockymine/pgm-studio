using PgmStudio.Build.Composition;
using PgmStudio.Export.Authors.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests.Composition;

/// <summary>The form of a front line: the spine at the hub, the arms towards the enemy.</summary>
public class FrontlineBoxEmitterTests
{
    private static Compound? Fill(int width, int depth, CompoundForm form, out Findings refused, IReadOnlyList<Span>? arms = null) =>
        FrontlineBoxEmitter.Fill(new Box("frontline", TeamRoles.FrontLine, ColumnRect.FromSize(0, 0, width, depth), LaneWidth: 2), Side.North, form, out refused, arms);

    private static IReadOnlyList<Span> Face(Compound front, int width, int depth) =>
        BoxInterfaces.On(front, ColumnRect.FromSize(0, 0, width, depth), Side.South).Runs;

    [Test]
    public async Task The_spine_is_whole_at_the_hub_and_the_arms_end_at_the_face()
    {
        foreach (var (form, face) in new (CompoundForm, Span[])[]
                 { (CompoundForm.I, [new(0, 8)]), (CompoundForm.L, [new(0, 6)]), (CompoundForm.U, [new(0, 2), new(6, 8)]) })
        {
            var front = Fill(8, 6, form, out _)!;
            await Assert.That(front.Room).IsNull();
            await Assert.That(BoxInterfaces.On(front, ColumnRect.FromSize(0, 0, 8, 6), Side.North).Runs).IsEquivalentTo(new[] { new Span(0, 8) });
            await Assert.That(Face(front, 8, 6)).IsEquivalentTo(face);
        }
    }

    [Test]
    public async Task The_arms_stated_for_it_are_the_ones_laid() =>
        await Assert.That(Face(Fill(10, 6, CompoundForm.U, out _, arms: [new(0, 2), new(4, 7)])!, 10, 6)).IsEquivalentTo(new Span[] { new(0, 2), new(4, 7) });

    [Test]
    [Arguments(4, 4, CompoundForm.L, FillRules.FormNotBuilt)]
    [Arguments(3, 3, CompoundForm.U, FillRules.FormNotBuilt)]
    [Arguments(8, 6, CompoundForm.Donut, FillRules.FormNotOffered)]
    public async Task What_is_not_laid_states_why(int width, int depth, CompoundForm form, string rule)
    {
        await Assert.That(Fill(width, depth, form, out var refused)).IsNull();
        await Assert.That(refused.Single().Rule).IsEqualTo(rule);
    }

    [Test]
    public async Task Drawn_arms_keep_their_widths_their_bay_and_their_ends()
    {
        var rng = new ComposeRng(7);
        foreach (var spine in new[] { 5, 6, 8, 10, 12 })
            for (var draw = 0; draw < 100; draw++)
            {
                if (FrontlineBoxEmitter.SampleArms(rng, spine, 1, cell: 4) is [var single])
                    await Assert.That(single.Length > spine - single.Length).IsTrue();
                if (FrontlineBoxEmitter.SampleArms(rng, spine, 2, cell: 4) is not [var low, var high]) continue;
                await Assert.That(Math.Min(low.Length, high.Length)).IsGreaterThanOrEqualTo(2);
                await Assert.That(Math.Max(low.Length, high.Length)).IsLessThanOrEqualTo(2 * Math.Min(low.Length, high.Length));
                await Assert.That(high.Min - low.Max).IsBetween(2, 4);
                await Assert.That(low.Min + spine - high.Max).IsLessThanOrEqualTo(spine / 3);
            }
    }
}
