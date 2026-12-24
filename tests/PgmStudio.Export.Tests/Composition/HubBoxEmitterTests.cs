using PgmStudio.Build.Composition;
using PgmStudio.Export.Authors.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests.Composition;

/// <summary>The form of a hub: what it covers, the sides it holds ground on, and its arms.</summary>
public class HubBoxEmitterTests
{
    private const int Lane = 2;

    private static Compound? Fill(int width, int depth, CompoundForm form, out Findings refused, IReadOnlyList<Span>? arms = null) =>
        HubBoxEmitter.Fill(new Box("hub", TeamRoles.Hub, ColumnRect.FromSize(10, 20, width, depth), Lane, new HubFill(form, Arms: arms)), out refused);

    private static int[] Runs(Compound hub, int width, int depth, Side side) =>
        [.. BoxInterfaces.On(hub, ColumnRect.FromSize(0, 0, width, depth), side).Runs.Select(run => run.Length)];

    [Test]
    [Arguments(CompoundForm.I, 6, 5, 1, new[] { 6 }, new[] { 6 }, new[] { 5 })]
    [Arguments(CompoundForm.L, 8, 6, 2, new[] { 8 }, new[] { 2 }, new[] { 6 })]
    [Arguments(CompoundForm.U, 6, 6, 3, new[] { 6 }, new[] { 2, 2 }, new[] { 6 })]
    [Arguments(CompoundForm.Donut, 9, 9, 4, new[] { 9 }, new[] { 9 }, new[] { 9 })]
    public async Task A_side_holds_ground_as_far_as_the_form_reaches_it(CompoundForm form, int width, int depth, int pieces, int[] north, int[] south, int[] west)
    {
        var hub = Fill(width, depth, form, out var refused)!;
        await Assert.That(refused).IsEmpty();
        await Assert.That(hub.Rects.Count).IsEqualTo(pieces);
        await Assert.That(hub.Room).IsNull();
        await Assert.That(Runs(hub, width, depth, Side.North)).IsEquivalentTo(north);
        await Assert.That(Runs(hub, width, depth, Side.South)).IsEquivalentTo(south);
        await Assert.That(Runs(hub, width, depth, Side.West)).IsEquivalentTo(west);
    }

    [Test]
    [Arguments(CompoundForm.P, 11, 6)]
    [Arguments(CompoundForm.DoubleHole, 11, 6)]
    [Arguments(CompoundForm.G, 11, 6)]
    [Arguments(CompoundForm.Donut, 5, 5)]
    [Arguments(CompoundForm.L, 4, 5)]
    [Arguments(CompoundForm.U, 6, 5)]
    public async Task A_form_fits_a_box_with_room_for_its_lanes_and_states_why_not_below_it(CompoundForm form, int width, int depth)
    {
        await Assert.That(Fill(width, depth, form, out _)).IsNotNull();
        await Assert.That(Fill(3, 3, form, out var refused)).IsNull();
        await Assert.That(refused.Single().Rule).IsEqualTo(FillRules.FormNotBuilt);
    }

    [Test]
    public async Task A_form_a_hub_does_not_take_is_named()
    {
        await Assert.That(Fill(20, 20, CompoundForm.TwoU, out var refused)).IsNull();
        await Assert.That(refused.Single().Rule).IsEqualTo(FillRules.FormNotOffered);
    }

    [Test]
    public async Task The_arms_stated_for_a_hub_are_the_ones_laid()
    {
        var hub = Fill(12, 5, CompoundForm.L, out _, arms: [new(0, 5)])!;
        await Assert.That(hub.Rects.Single(piece => piece.Part == CompoundParts.Leg).Rect.Width).IsEqualTo(5);
    }

    [Test]
    [Arguments(1)]
    [Arguments(2)]
    public async Task Drawn_arms_keep_their_width_and_the_bay_beside_them(int arms)
    {
        const int spine = 12;
        var widths = new HashSet<int>();
        for (ulong seed = 0; seed < 400; seed++)
        {
            if (new HubDesign(Lane, cell: 4, new ComposeRng(seed)).Arms(spine, arms) is not { } drawn) continue;
            await Assert.That(drawn.Count).IsEqualTo(arms);
            await Assert.That(drawn.All(arm => arm.Min >= 0 && arm.Max <= spine && arm.Length is >= Lane and <= 5)).IsTrue();
            if (arms == 1) await Assert.That(spine - drawn[0].Length).IsGreaterThanOrEqualTo(Lane);
            else await Assert.That(drawn[1].Min - drawn[0].Max).IsBetween(Lane, 2 * Lane);
            widths.UnionWith(drawn.Select(arm => arm.Length));
        }
        await Assert.That(widths).Contains(5).Because("two and a half lanes are reached");
    }

    [Test]
    public async Task Arms_that_cannot_fill_a_long_spine_are_not_drawn()
    {
        await Assert.That(HubDesign.PlainArms(20, 2, Lane)).IsNull();
        await Assert.That(new HubDesign(Lane, cell: 4, new ComposeRng(1)).Arms(20, 2)).IsNull();
        var plain = HubDesign.PlainArms(11, 2, Lane)!;
        await Assert.That(plain[1].Min - plain[0].Max).IsLessThanOrEqualTo(2 * Lane);
    }
}
