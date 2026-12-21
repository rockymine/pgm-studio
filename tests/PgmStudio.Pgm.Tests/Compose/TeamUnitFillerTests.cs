using PgmStudio.Geom;
using PgmStudio.Build.Composition;
using PgmStudio.Build.Composition.Shapes;

namespace PgmStudio.Pgm.Tests.Compose;

/// <summary>The offer-consumption seam: the hub emits first as the constraint source, and a
/// neighbour box fills at the width <b>its own joint</b> was granted (that offer's <c>WidthClass</c> is the
/// neighbour's lane width). Docking an un-offered edge is a directed error.</summary>
public class TeamUnitFillerTests
{
    private static readonly Box HubBox = new("hub", BoxKind.Hub, ColumnRect.FromSize(0, 0, 6, 6), 36);

    private static Compound Hub() =>
        HubBoxEmitter.Fill(HubBox, CompoundForm.I, laneWidth: 2)!;

    /// <summary>A hub joint granting <paramref name="width"/> over the dock <c>[start, start+len)</c> on
    /// <paramref name="edge"/> — the allocator's per-dock grant.</summary>
    private static BoxJoint Joint(Side edge, int width, int start = 0, int len = 6, string nb = "nb") =>
        new("hub", nb, new EdgeSpan(edge, new Span(start, start + len)), width);

    [Test]
    public async Task A_neighbour_consumes_the_width_its_own_joint_was_granted()
    {
        var hub = Hub();
        await Assert.That(TeamUnitFiller.GrantedLaneWidth(HubBox, hub, Joint(Side.South, 4), Side.South)).IsEqualTo(4);
        await Assert.That(TeamUnitFiller.GrantedLaneWidth(HubBox, hub, Joint(Side.East, 2), Side.East)).IsEqualTo(2);
    }

    [Test]
    public async Task Two_neighbours_on_one_edge_each_consume_their_own_width()
    {
        // the third wool doubles onto the spawn's side: same hub edge, same run on a solid hub, two widths.
        // An edge- (or run-) keyed lookup would hand one of them the other's laneWidth.
        var hub = Hub();
        var spawnJoint = Joint(Side.South, 3, start: 0, len: 3, nb: "spawn");
        var woolJoint = Joint(Side.South, 2, start: 3, len: 2, nb: "wool-c");

        await Assert.That(TeamUnitFiller.GrantedLaneWidth(HubBox, hub, spawnJoint, Side.South)).IsEqualTo(3);
        await Assert.That(TeamUnitFiller.GrantedLaneWidth(HubBox, hub, woolJoint, Side.South)).IsEqualTo(2);
    }

    [Test]
    public async Task An_ungranted_joint_falls_back_to_what_its_run_can_support()
    {
        // a derived (not allocated) partition carries no offer — the dock reads the capacity of the run it
        // lands on: the U's South edge is two 2-cell leg tips, its North one full 6-cell run
        var hub = HubBoxEmitter.Fill(new Box("hub", BoxKind.Hub, ColumnRect.FromSize(0, 0, 6, 6), 36),
            CompoundForm.U, laneWidth: 2)!;
        var onTip = new BoxJoint("hub", "nb", new EdgeSpan(Side.South, new Span(4, 6)), null);
        var onSpine = new BoxJoint("hub", "nb", new EdgeSpan(Side.North, new Span(0, 6)), null);

        await Assert.That(TeamUnitFiller.GrantedLaneWidth(HubBox, hub, onTip, Side.South)).IsEqualTo(CompoundEdges.LaneWidthOn(2));
        await Assert.That(TeamUnitFiller.GrantedLaneWidth(HubBox, hub, onSpine, Side.North)).IsEqualTo(CompoundEdges.LaneWidthOn(6));
    }

    [Test]
    public async Task Consuming_an_edge_the_hub_did_not_offer_is_a_directed_error()
    {
        // a hub that offers only its North edge — an ungranted dock on the South has nothing to consume
        var hub = new Compound([new Piece(ColumnRect.FromSize(0, 0, 6, 1), CompoundParts.Bar)], []);
        var ungranted = new BoxJoint("hub", "nb", new EdgeSpan(Side.South, new Span(0, 6)), null);
        await Assert.That(() => TeamUnitFiller.GrantedLaneWidth(HubBox, hub, ungranted, Side.South)).Throws<ComposeException>();
    }

    [Test]
    public async Task A_spawn_neighbour_fills_at_the_width_the_hub_offered()
    {
        var hub = Hub();
        // the spawn box sits below the hub, docking the hub's South edge with its North mouth, granted w4
        var spawnBox = new Box("spawn-a", BoxKind.Spawn, ColumnRect.FromSize(0, 6, 4, 10), 40);
        var laneWidth = TeamUnitFiller.GrantedLaneWidth(HubBox, hub, Joint(Side.South, 4), Side.South);
        var spawn = SpawnBoxEmitter.Fill(spawnBox, Side.North, CompoundForm.I, laneWidth, flip: false);

        await Assert.That(spawn).IsNotNull();
        // filled at laneWidth 4: the spawn corridor is four cells wide across the mouth
        await Assert.That(spawn!.Pieces.Any(p => p.Rect.Width == 4)).IsTrue();
    }

    [Test]
    public async Task A_wool_neighbour_fills_at_the_hubs_w2_edge_through_the_gated_filler()
    {
        var hub = Hub();
        // wool production is w2-only, so the wool's joint grants w2
        var family = FillMenu.FamiliesFor(2, 2)[0];
        // docks the hub's East (vertical) edge with its West mouth: the lane runs rightward into the box width
        var woolBox = new Box("wool-a", BoxKind.Wool, ColumnRect.FromSize(8, 0, 12, 6), 40);
        var laneWidth = TeamUnitFiller.GrantedLaneWidth(HubBox, hub, Joint(Side.East, 2), Side.East);
        await Assert.That(BoxFiller.Fill(woolBox, Side.West, laneWidth, family, out _)).IsNotNull();
    }

    [Test]
    public async Task Fills_an_allocated_hub_spawn_wool_partition_into_a_unit()
    {
        // the allocated partition: hub in the centre, spawn below it (docking the hub's w4 South), a wool to
        // the right (docking the hub's w2 East) — the hub's width plan riding on the joint offers
        var partition = new BoxLayout(
            [
                new Box("hub", BoxKind.Hub, ColumnRect.FromSize(0, 0, 6, 6), 36),
                new Box("spawn", BoxKind.Spawn, ColumnRect.FromSize(0, 6, 6, 12), 72),
                new Box("wool-a", BoxKind.Wool, ColumnRect.FromSize(8, 0, 14, 6), 84),
            ],
            [
                new BoxJoint("hub", "spawn", new EdgeSpan(Side.South, new Span(0, 6)), 4),
                new BoxJoint("hub", "wool-a", new EdgeSpan(Side.East, new Span(0, 6)), 2),
            ]);

        var filled = TeamUnitFiller.Fill(partition, new ComposeRng(1))!;

        await Assert.That(filled.SpawnFacing).IsEqualTo("front");                       // behind the hub, it faces through it
        await Assert.That(filled.Wools.Count).IsEqualTo(1);
        // every team-unit box kind emitted its pieces, hub-first
        await Assert.That(filled.Pieces.Any(p => p.Box.Kind == BoxKind.Hub)).IsTrue();
        await Assert.That(filled.Pieces.Any(p => p.Box.Kind == BoxKind.Spawn)).IsTrue();
        await Assert.That(filled.Pieces.Any(p => p.Box.Kind == BoxKind.Wool)).IsTrue();
        // the spawn/wool rooms are the placements' pieces
        await Assert.That(filled.Pieces.Any(p => p.Id == filled.Spawn.Piece)).IsTrue();
        await Assert.That(filled.Pieces.Any(p => p.Id == filled.Wools[0].Piece)).IsTrue();
    }

    [Test]
    public async Task A_partition_with_no_spawn_is_a_directed_null()
    {
        var partition = new BoxLayout(
            [new Box("hub", BoxKind.Hub, ColumnRect.FromSize(0, 0, 6, 6), 36)], []);
        await Assert.That(TeamUnitFiller.Fill(partition, new ComposeRng(1))).IsNull();
    }

    [Test]
    public async Task Fills_a_frontline_join_with_its_face_toward_the_axis()
    {
        // hub with a spawn behind (South) and a frontline in front (North), docking the hub's w4 front edge
        var partition = new BoxLayout(
            [
                new Box("hub", BoxKind.Hub, ColumnRect.FromSize(0, 10, 6, 6), 36),
                new Box("spawn", BoxKind.Spawn, ColumnRect.FromSize(0, 16, 6, 12), 72),
                new Box("frontline", BoxKind.Frontline, ColumnRect.FromSize(0, 0, 12, 10), 120),
            ],
            [
                new BoxJoint("hub", "spawn", new EdgeSpan(Side.South, new Span(0, 6)), 4),
                new BoxJoint("hub", "frontline", new EdgeSpan(Side.North, new Span(0, 6)), 4),
            ]);

        var filled = TeamUnitFiller.Fill(partition, new ComposeRng(3))!;

        // the frontline emitted its terrain but no room (a join, not a placement)
        var front = filled.Pieces.Where(p => p.Box.Kind == BoxKind.Frontline).ToList();
        await Assert.That(front).IsNotEmpty();
        await Assert.That(filled.Wools.Count).IsEqualTo(0);
        // it docks the hub's North edge, so its spine lies along its South edge against the hub and its tips reach
        // the opposite North edge — toward the axis, away from the hub
        await Assert.That(front.Any(p => p.Rect.MinZ + p.Rect.Depth == 10)).IsTrue();
        await Assert.That(front.Any(p => p.Rect.MinZ == 0)).IsTrue();
    }
}
