using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;

namespace PgmStudio.Pgm.Tests.Authoring;

using Dict = Dictionary<string, object?>;

/// <summary>A protected area drawn as a ring reaches map.xml, the other side and the room with its own ground.</summary>
public sealed class RegionRingTests
{
    // An L of 10 by 10 blocks without its corner of 6 by 6.
    private static readonly RegionRing Ell = new([[0, 0], [10, 0], [10, 4], [4, 4], [4, 10], [0, 10]]);

    private static MapIntent Board(params RegionRing[] protection) => new()
    {
        Teams = [new TeamDef { Id = "red-team", Name = "Red", Color = "red" }, new TeamDef { Id = "blue-team", Name = "Blue", Color = "blue" }],
        Symmetry = new Fold(FoldMode.MirrorX, 0, 0),
        Spawns = [new SpawnIntent { Id = "spawn-red", Team = "red-team", X = 2.5, Z = 2.5, Height = new Height.Absolute(8), Protection = [.. protection] }],
    };

    private static Dict RegionsOf(MapIntent intent)
    {
        var doc = new Dict();
        TeamsGenerator.Apply(doc, intent);
        return (Dict)doc["regions"]!;
    }

    [Test]
    public async Task A_ring_that_is_a_rectangle_is_written_as_one()
    {
        var region = (Dict)RegionsOf(Board(new Rectangle(0, 0, 10, 10)))["red-spawn"]!;
        await Assert.That(region["type"]).IsEqualTo("rectangle");
    }

    [Test]
    public async Task A_ring_with_a_notch_is_written_as_the_rectangles_that_hold_its_blocks()
    {
        var regions = RegionsOf(Board(Ell));
        var region = (Dict)regions["red-spawn"]!;
        await Assert.That(region["type"]).IsEqualTo("union");
        var held = ((List<object?>)region["children"]!).Select(id => (Dict)((Dict)regions[(string)id!]!)["bounds_2d"]!)
            .Select(bounds => ((Dict)bounds["min"]!, (Dict)bounds["max"]!))
            .Select(bounds => new ColumnRect(Whole(bounds.Item1["x"]), Whole(bounds.Item1["z"]), Whole(bounds.Item2["x"]), Whole(bounds.Item2["z"])));
        await Assert.That(Columns.Of(held.ToList())).IsEquivalentTo(Ell.Columns());
    }

    [Test]
    public async Task A_ring_is_carried_to_the_other_side_with_its_notch()
    {
        var copy = SymmetryExpander.Expand(Board(Ell)).Spawns.Single(spawn => spawn.Team == "blue-team");
        await Assert.That(copy.Protection.Ground().Contains(-2, 9)).IsTrue();
        await Assert.That(copy.Protection.Ground().Contains(-9, 9)).IsFalse();
        await Assert.That(copy.Protection.Ground().Count).IsEqualTo(64);
    }

    [Test]
    public async Task A_house_reaching_into_the_notch_is_refused()
    {
        var (moved, refused) = PlayPieceHouse.Apply(Board(Ell), "spawn-red", RoomHouse.Over(new Rectangle(0, 0, 8, 8)));
        await Assert.That(moved).IsNull();
        await Assert.That(refused.Refusals.Single().Rule).IsEqualTo(RoomFrameRules.FootprintOffPiece);
    }

    [Test]
    public async Task A_move_carries_the_ring_and_a_resize_stretches_it()
    {
        var (moved, _) = PlayPieceMove.Apply(Board(Ell), "spawn-red", null, new Rectangle(5, 0, 15, 10));
        await Assert.That(moved!.Spawns[0].Protection[0]).IsEqualTo(new RegionRing([[5, 0], [15, 0], [15, 4], [9, 4], [9, 10], [5, 10]]));
        var (resized, _) = PlayPieceMove.Apply(Board(Ell), "spawn-red", null, new Rectangle(0, 0, 20, 10));
        await Assert.That(resized!.Spawns[0].Protection[0]).IsEqualTo(new RegionRing([[0, 0], [20, 0], [20, 4], [8, 4], [8, 10], [0, 10]]));
    }

    private static int Whole(object? bound) => (int)Convert.ToDouble(bound);
}
