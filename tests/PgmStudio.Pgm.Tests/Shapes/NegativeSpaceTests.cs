using PgmStudio.Build.Composition.Shapes;
using PgmStudio.Geom;

namespace PgmStudio.Pgm.Tests.Shapes;

/// <summary>The empty spaces a compound leaves within its bounds, classed by how many directions wall them.</summary>
public sealed class NegativeSpaceTests
{
    private const int LaneWidth = 3;

    private static async Task Leaves(Compound compound, int notches = 0, int bays = 0, int holes = 0)
    {
        var spaces = NegativeSpace.Of(Columns.Of([.. compound.Rects.Select(piece => piece.Rect)]));

        await Assert.That(spaces.Count(space => space.Kind == NegativeSpaceKinds.Notch)).IsEqualTo(notches);
        await Assert.That(spaces.Count(space => space.Kind == NegativeSpaceKinds.Bay)).IsEqualTo(bays);
        await Assert.That(spaces.Count(space => space.Kind == NegativeSpaceKinds.Hole)).IsEqualTo(holes);
        await Assert.That(spaces.Count).IsEqualTo(notches + bays + holes);
    }

    [Test]
    public async Task A_rectangle_and_a_straight_lane_leave_none()
    {
        await Leaves(CompoundEmitter.Rectangle(6 * LaneWidth, 4 * LaneWidth));
        await Leaves(ShapeEmitter.Emit(CompoundForm.I, 9, 15, LaneWidth));
    }

    [Test]
    public async Task Where_the_arms_stand_decides_between_notch_and_bay()
    {
        await Leaves(CompoundEmitter.SpineArms(LaneWidth, 1), notches: 2);
        await Leaves(CompoundEmitter.SpineArms(LaneWidth, [0, 4 * LaneWidth], 5 * LaneWidth), bays: 1);
        await Leaves(CompoundEmitter.SpineArms(LaneWidth, [0, 2 * LaneWidth], 5 * LaneWidth), notches: 1, bays: 1);
        await Leaves(CompoundEmitter.SpineArms(LaneWidth, [0, 2 * LaneWidth, 4 * LaneWidth], 5 * LaneWidth), bays: 2);
    }

    [Test]
    public async Task Rings_leave_their_holes()
    {
        await Leaves(CompoundEmitter.Donut(LaneWidth, 5 * LaneWidth, 5 * LaneWidth), holes: 1);
        await Leaves(CompoundEmitter.DoubleHole(LaneWidth, 4 * LaneWidth, 5 * LaneWidth, uW: 3 * LaneWidth, uH: 5 * LaneWidth, uz: 0), holes: 2);
        await Leaves(CompoundEmitter.TwoU(LaneWidth, 5 * LaneWidth), bays: 1, holes: 2);
        await Leaves(CompoundEmitter.P(LaneWidth, 4 * LaneWidth, 5 * LaneWidth), notches: 2, holes: 1);
    }

    [Test]
    public async Task Forms_ending_in_a_room_leave_what_their_bends_wrap()
    {
        await Leaves(ShapeEmitter.Emit(CompoundForm.L, 15, 18, LaneWidth), notches: 1);
        await Leaves(ShapeEmitter.Emit(CompoundForm.Z, 15, 21, LaneWidth), notches: 2);
        await Leaves(ShapeEmitter.Emit(CompoundForm.Scythe, 18, 15, LaneWidth), notches: 1, bays: 1);
        await Leaves(ShapeEmitter.Emit(CompoundForm.U, 15, 18, LaneWidth), notches: 2, bays: 1);
    }

    [Test]
    public async Task The_recess_of_a_clamp_is_a_bay_only_with_its_room()
    {
        var clamp = ShapeEmitter.Emit(CompoundForm.Clamp, 12, 15, LaneWidth);

        await Leaves(clamp, bays: 1);
        await Leaves(clamp with { Rects = [.. clamp.Rects.Where(rect => rect != clamp.Room)] }, notches: 1);
    }
}
