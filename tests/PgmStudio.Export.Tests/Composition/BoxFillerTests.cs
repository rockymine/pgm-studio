using PgmStudio.Build.Composition;
using PgmStudio.Export.Authors.Composition;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests.Composition;

/// <summary>A form laid in a wool or spawn box, and the findings of one that is not.</summary>
public sealed class BoxFillerTests
{
    private const int Lane = 2;

    private static Box Wool(int width, int depth, CompoundForm form, RoomPlacement placement = RoomPlacement.Inline) =>
        new("wool-a", TeamRoles.Wool, ColumnRect.FromSize(3, 5, width, depth), Lane, Wool: WoolFill.Straight with { Family = form, Placement = placement });

    [Test]
    public async Task Each_form_a_wool_takes_docks_by_any_side_and_stays_in_its_box()
    {
        foreach (var form in FillMenu.For(TeamRoles.Wool))
            foreach (var mouth in new[] { Side.North, Side.South, Side.West, Side.East })
            {
                var compound = BoxFiller.Fill(Wool(20, 22, form), mouth, out var refused);
                await Assert.That(refused).IsEmpty().Because($"{form} by its {mouth} side");
                await Assert.That(ShapeClassifier.Classify(compound!).Family).IsEqualTo(form);
                await Assert.That(compound!.Rects.All(piece => piece.Rect is { MinX: >= 0, MinZ: >= 0, MaxX: <= 20, MaxZ: <= 22 })).IsTrue();
                var room = compound.Room!.Rect;
                var (x, z) = compound.Marker!.Value;
                await Assert.That(x >= room.MinX && x <= room.MaxX && z >= room.MinZ && z <= room.MaxZ).IsTrue();
            }
    }

    [Test]
    [Arguments(CompoundForm.L)]
    [Arguments(CompoundForm.Z)]
    [Arguments(CompoundForm.Donut)]
    public async Task A_flip_mirrors_the_entry_along_the_mouth(CompoundForm family)
    {
        // a single-entry family docked on a box's top: flipped, its entry lands at the mirror position along
        // that edge, so an overhanging dock can hang the compound either way
        const int laneWidth = 3;
        var fill = WoolFill.Straight with { Family = family };
        var (along, depth) = WoolBoxEmitter.Least(fill, laneWidth);
        var box = new Box("probe", TeamRoles.Wool, ColumnRect.FromSize(0, 0, along + 2, depth + 2), laneWidth, Wool: fill);
        var plain = BoxFiller.EntryOn(box, Side.North);
        var flipped = BoxFiller.EntryOn(box with { Wool = fill with { Flip = true } }, Side.North);
        await Assert.That(plain).IsNotNull();
        await Assert.That(flipped!.Value.Min).IsEqualTo(along + 2 - plain!.Value.Max);
        await Assert.That(flipped.Value.Min).IsNotEqualTo(plain.Value.Min);
    }

    [Test]
    public async Task A_form_a_wool_does_not_take_is_named()
    {
        await Assert.That(BoxFiller.Fill(Wool(20, 20, CompoundForm.Scythe), Side.North, out var refused)).IsNull();
        await Assert.That(refused.Single().Rule).IsEqualTo(FillRules.FormNotOffered);
    }

    [Test]
    public async Task A_room_beside_a_form_that_has_no_place_for_it_is_refused()
    {
        await Assert.That(BoxFiller.Fill(Wool(20, 20, CompoundForm.L, RoomPlacement.SideTuck), Side.North, out var refused)).IsNull();
        await Assert.That(refused.Single().Rule).IsEqualTo(FillRules.FormNotBuilt);
    }

    /// <summary>A donut needs 7 by 5 cells or more; the least size is stated for the box as it lies, on whichever side the hub is.</summary>
    [Test]
    public async Task A_box_that_is_too_small_states_the_least_size_of_each_short_side()
    {
        foreach (var mouth in new[] { Side.North, Side.West })
        {
            await Assert.That(BoxFiller.Fill(Wool(3, 3, CompoundForm.Donut), mouth, out var refused)).IsNull();
            await Assert.That(refused.All(finding => finding.Rule == FillRules.BoxTooSmall)).IsTrue();
            int Least(string field) => (int)refused.Single(finding => finding.Field == field).Measured!.Low!.Value;
            var least = Wool(Least(FillFindings.Width), Least(FillFindings.Depth), CompoundForm.Donut);
            await Assert.That(BoxFiller.Fill(least, mouth, out _)).IsNotNull();
        }
    }

    [Test]
    public async Task A_side_that_is_long_enough_has_no_finding()
    {
        BoxFiller.Fill(Wool(30, 1, CompoundForm.I), Side.North, out var refused);
        await Assert.That(refused.Single().Field).IsEqualTo(FillFindings.Depth);
    }

    [Test]
    public async Task A_spawn_takes_a_lane_or_one_bend_and_states_why_it_does_not_fit()
    {
        var box = new Box("spawn", TeamRoles.Spawn, ColumnRect.FromSize(0, 0, 2, 2), Lane);
        await Assert.That(SpawnBoxEmitter.Fill(box, Side.West, CompoundForm.L, out var small)).IsNull();
        await Assert.That(small.All(finding => finding.Rule == FillRules.BoxTooSmall)).IsTrue();
        await Assert.That(SpawnBoxEmitter.Fill(box, Side.West, CompoundForm.U, out var other)).IsNull();
        await Assert.That(other.Single().Rule).IsEqualTo(FillRules.FormNotOffered);
    }
}
