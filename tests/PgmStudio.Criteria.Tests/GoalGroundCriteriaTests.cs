using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>A wool monument is judged against the columns of every layer of ground, and not before they are known.</summary>
public sealed class GoalGroundCriteriaTests
{
    private static readonly WoolIntent Wool = new() { Owner = "red", Color = "red", Spawn = new Pt(0, 1, 0), Monuments = [new MonumentIntent { Team = "blue", Location = new Pt(5, 9, 0) }] };

    private static List<Judgement> Judge(StatedLayout? stated) =>
        [.. CriteriaCatalogue.Judge(new Space(new WorldProvenance(), new VoxelWorld(), Standing: Standing.Stated(new MapIntent { Wools = [Wool] }), Layout: stated),
            GoalGroundCriteria.WoolMonumentOverGround)];

    private static StatedLayer Layer(string name, bool ofAPiece, params Column[] columns) => new(name, columns.ToDictionary(column => column, _ => 0), ofAPiece);

    [Test]
    public async Task A_monument_with_no_layer_in_its_column_fails_under_the_team_of_its_wool()
    {
        var judged = Judge(new([], [Layer("ground", false, (0, 0), (4, 0))])).Single();
        await Assert.That((judged.Met, $"{judged.Subject}", judged.Where[0])).IsEqualTo((false, "red", new BlockPlace(5, 9, 0)));
    }

    [Test]
    public async Task Any_layer_holds_a_monument_a_piece_brought_its_ground_or_not()
    {
        await Assert.That(Judge(new([], [Layer("ground", false, (5, 0))])).Single().Met).IsTrue();
        await Assert.That(Judge(new([], [Layer("ground", false, (0, 0)), Layer("deck", true, (5, 0))])).Single().Met).IsTrue();
    }

    [Test]
    public async Task No_monument_is_judged_while_the_layers_are_unknown()
    {
        await Assert.That(Judge(null)).IsEmpty();
        await Assert.That(Judge(new([]))).IsEmpty();
    }
}
