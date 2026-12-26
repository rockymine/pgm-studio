using PgmStudio.Minecraft.Movement;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.World;
using PgmStudio.Vocabulary;

using PgmStudio.Tests;
namespace PgmStudio.Export.Tests;

/// <summary>
/// A walked route's own profile: the steps that are not a plain walk, classed the way
/// <see cref="Step.Word"/> classes them, and what the provenance record names beside the route.
/// </summary>
public sealed class WalkProfileTests
{
    private static WalkPath Path(params (int X, int Z, int Y)[] places) =>
        new([.. places.Select(place => new WalkPlace(place.X, place.Z, place.Y))], default);

    [Test]
    public async Task A_route_that_never_leaves_a_walk_has_no_events()
    {
        var path = Path((0, 0, 10), (1, 0, 10), (2, 0, 11), (3, 0, 10));   // rises of 0, 1, -1: all within a walk
        await Assert.That(WalkProfile.Events(path, new WorldProvenance())).IsEmpty();
    }

    [Test]
    public async Task A_climb_a_bigger_climb_and_a_fall_each_class_as_their_own_word()
    {
        var path = Path((0, 0, 10), (1, 0, 12), (2, 0, 20), (3, 0, 10));
        var events = WalkProfile.Events(path, new WorldProvenance());

        await Assert.That(events.Count).IsEqualTo(3);
        await Assert.That(events[0]).IsEqualTo(new WalkProfile.Event(1, 0, 2, "climb"));
        await Assert.That(events[1]).IsEqualTo(new WalkProfile.Event(2, 0, 8, "climb"));
        await Assert.That(events[2]).IsEqualTo(new WalkProfile.Event(3, 0, -10, "fall"));
    }

    /// <summary>A plan's wall is a step the map states, so the climb onto it and the drop off it are the
    /// wall's, and the greatest difference is the ground's.</summary>
    [Test]
    public async Task A_step_onto_or_off_a_stated_wall_is_the_wall_and_not_the_worst_step()
    {
        var path = Path((0, 0, 14), (1, 0, 16), (2, 0, 20), (3, 0, 14), (4, 0, 14));
        var provenance = new WorldProvenance();
        provenance.Lay(2, 0, 14, 19, new PieceId("wall", "0", 0));

        var profile = WalkProfile.Of(path, provenance, 1);

        await Assert.That(profile.Events.Select(step => step.Word).ToList())
            .IsEquivalentTo(new[] { "climb", WalkProfile.WallWord, WalkProfile.WallWord });
        await Assert.That(profile.GreatestDifference).IsEqualTo(2).Because("the one-block climb is the ground's greatest difference");
        await Assert.That(profile.Up).IsEqualTo(2);
        await Assert.That(profile.Down).IsEqualTo(1);
    }

    [Test]
    public async Task A_stair_of_one_block_counts_every_step_and_names_no_event()
    {
        var profile = WalkProfile.Of(Path((0, 0, 10), (1, 0, 11), (2, 0, 12), (3, 0, 13), (4, 0, 14)), new WorldProvenance(), 1);

        await Assert.That(profile.Events).IsEmpty();
        await Assert.That((profile.Up, profile.Down, profile.GreatestDifference)).IsEqualTo((4, 0, 1));
    }

    [Test]
    public async Task A_step_two_or_three_down_is_a_drop()
    {
        var events = WalkProfile.Events(Path((0, 0, 10), (1, 0, 8), (2, 0, 5)), new WorldProvenance());

        await Assert.That(events.Select(step => (step.Word, step.Difference)).ToList())
            .IsEquivalentTo(new[] { ("drop", -2), ("drop", -3) });
    }

    [Test]
    public async Task Beside_finds_a_claim_within_the_radius_and_leaves_out_an_excluded_kind()
    {
        var path = Path((0, 0, 10), (1, 0, 10), (2, 0, 10));
        var provenance = new WorldProvenance();
        provenance.Lay(3, 0, 10, 14, new PieceId("tree", "t1", 0));    // 1 cell off the route
        provenance.Lay(1, 1, 10, 14, new PieceId("flora", "f1", 0));   // in range, excluded kind

        var found = WalkProfile.Beside(path, provenance, 2);

        await Assert.That(found.Count).IsEqualTo(1);
        await Assert.That(found[0].Owner.Kind).IsEqualTo("tree");
        await Assert.That(found[0].Distance).IsEqualTo(1);
    }

    /// <summary>A route that crosses a wall, a wool room's redstone line and a control point passes all three,
    /// and each is named beside it.</summary>
    [Test]
    [Arguments("wall")]
    [Arguments(PieceKinds.RedstoneLine)]
    [Arguments(PieceKinds.ControlPoint)]
    public async Task Beside_names_a_structure_the_route_passes_through(string kind)
    {
        var path = Path((0, 0, 10), (1, 0, 14), (2, 0, 10));
        var provenance = new WorldProvenance();
        provenance.Lay(1, 0, 10, 14, new PieceId(kind, "0", 0));

        var found = WalkProfile.Beside(path, provenance, 1);

        await Assert.That(found.Select(near => near.Owner.Kind).ToList()).IsEquivalentTo(new[] { kind });
        await Assert.That(found[0].Distance).IsEqualTo(0);
    }

    [Test]
    public async Task Beside_keeps_the_nearest_cell_when_one_owner_covers_more_than_one()
    {
        var path = Path((0, 0, 10));
        var provenance = new WorldProvenance();
        var owner = new PieceId("house", "h1", 0);
        provenance.Lay(2, 0, 10, 14, owner);
        provenance.Lay(1, 0, 10, 14, owner);   // nearer — this is "the first cell met"

        var found = WalkProfile.Beside(path, provenance, 3);

        await Assert.That(found.Count).IsEqualTo(1);
        await Assert.That(found[0].Distance).IsEqualTo(1);
        await Assert.That((found[0].X, found[0].Z)).IsEqualTo((1, 0));
    }

    [Test]
    public async Task A_radius_of_zero_finds_nothing()
    {
        var path = Path((0, 0, 10));
        var provenance = new WorldProvenance();
        provenance.Lay(0, 0, 10, 14, new PieceId("tree", "t1", 0));

        await Assert.That(WalkProfile.Beside(path, provenance, 0)).IsEmpty();
    }
}
