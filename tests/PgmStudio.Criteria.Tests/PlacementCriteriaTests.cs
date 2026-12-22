using PgmStudio.Tests;
using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class PlacementCriteriaTests
{
    private static Piece Tree(string unit, int x, int turn, int image = 0) =>
        new(new PieceId(PieceKinds.Tree, unit, image), new Placement(new Frame((x, 0), Turns.Quarters(turn / 90)), Height.OnGround), Recipe: "oak-great-3");

    private static WorldProvenance Placed(params Piece[] trees)
    {
        var record = new WorldProvenance();
        foreach (var tree in trees)
        {
            record.List(tree);
            record.Lay([tree.Placement.Frame.Origin], 0, 4, tree.Id);
        }
        return record;
    }

    [Test]
    public async Task Four_copies_at_one_turn_fail_both_and_four_turns_pass_both()
    {
        var same = Failing.Of(new Space(Placed(Tree("a", 0, 0), Tree("b", 10, 0), Tree("c", 20, 0), Tree("d", 30, 0))), PlacementCriteria.All);
        var turned = Failing.Of(new Space(Placed(Tree("a", 0, 0), Tree("b", 10, 90), Tree("c", 20, 180), Tree("d", 30, 270))), PlacementCriteria.All);

        foreach (var criterion in PlacementCriteria.All)
            await Assert.That(same.Count(judgement => judgement.Criterion == criterion)).IsEqualTo(4);
        await Assert.That(turned).IsEmpty();
    }

    [Test]
    public async Task A_tree_being_placed_is_not_judged_against_copies_that_may_still_follow()
    {
        var space = new Space(Placed(Tree("a", 0, 0), Tree("b", 10, 0)));
        var asked = CriteriaCatalogue.AtPlacement(space, Tree("b", 10, 0)).Select(judgement => judgement.Criterion).ToList();
        await Assert.That(asked.Intersect(PlacementCriteria.All)).IsEmpty();
    }

    [Test]
    public async Task A_symmetry_image_at_the_same_turn_is_not_a_second_copy()
    {
        var judged = CriteriaCatalogue.Judge(new Space(Placed(Tree("a", 0, 0), Tree("a", 50, 0, image: 1))), PlacementCriteria.All);

        await Assert.That(judged).IsEmpty();
    }
}
