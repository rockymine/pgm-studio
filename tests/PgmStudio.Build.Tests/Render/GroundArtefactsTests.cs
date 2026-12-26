
using PgmStudio.Geom;
using PgmStudio.Build.Render;

namespace PgmStudio.Build.Tests.Render;

/// <summary>The small-scale artefacts of a ground surface, read by local predicates over its columns' tops.</summary>
public sealed class GroundArtefactsTests
{
    private static Dictionary<Column, int> Ground(int width, int depth, Func<int, int, int> top)
    {
        var surface = new Dictionary<Column, int>();
        for (var x = 0; x < width; x++)
            for (var z = 0; z < depth; z++)
                surface[(x, z)] = top(x, z);
        return surface;
    }

    private static List<GroundArtefact> Of(List<GroundArtefact> found, GroundArtefactKind kind)
        => [.. found.Where(artefact => artefact.Kind == kind)];

    [Test]
    public async Task Level_ground_has_no_artefact()
    {
        await Assert.That(GroundArtefacts.Find(Ground(20, 20, (_, _) => 10))).IsEmpty();
    }

    [Test]
    public async Task A_pad_raised_five_over_level_ground_is_a_lip_round_its_rim()
    {
        var found = GroundArtefacts.Find(Ground(20, 20, (x, z) => x is >= 6 and <= 13 && z is >= 6 and <= 13 ? 15 : 10));
        var lip = Of(found, GroundArtefactKind.Lip).Single();
        await Assert.That(lip.Cells.Count).IsEqualTo(28);
        await Assert.That(lip.Measure).IsEqualTo(5);
    }

    [Test]
    public async Task A_hillside_falling_three_a_block_is_no_lip()
    {
        var found = GroundArtefacts.Find(Ground(20, 8, (x, _) => 70 - 3 * x));
        await Assert.That(Of(found, GroundArtefactKind.Lip)).IsEmpty();
    }

    [Test]
    public async Task Two_large_flats_six_apart_have_a_flat_face_on_each_rim_and_the_ramp_between_no_lip()
    {
        var found = GroundArtefacts.Find(Ground(24, 12, (x, _) => x < 12 ? 10 : 10 + Math.Min(6, 3 * (x - 11))));
        var joins = Of(found, GroundArtefactKind.FlatJoin);
        await Assert.That(joins.Select(face => face.Cells.Select(cell => cell.X).Distinct().Single())).IsEquivalentTo([10, 14]);
        await Assert.That(joins.All(face => face.Measure == 6)).IsTrue();
        await Assert.That(Of(found, GroundArtefactKind.Lip)).IsEmpty();
    }

    [Test]
    public async Task A_column_under_all_four_neighbours_is_a_hole_as_deep_as_the_lowest_of_them()
    {
        var surface = Ground(9, 9, (x, z) => x == 4 && z == 4 ? 7 : 10);
        surface[(5, 4)] = 9;
        var found = GroundArtefacts.Find(surface);
        var hole = Of(found, GroundArtefactKind.Hole).Single();
        await Assert.That(hole.At).IsEqualTo((4, 4));
        await Assert.That(hole.Measure).IsEqualTo(2);
        await Assert.That(hole.Top).IsEqualTo(7);
    }

    [Test]
    public async Task A_column_over_all_eight_neighbours_is_a_lone_block_and_nothing_else()
    {
        var found = GroundArtefacts.Find(Ground(9, 9, (x, z) => x == 4 && z == 4 ? 12 : 10));
        await Assert.That(found.Select(artefact => artefact.Kind)).IsEquivalentTo([GroundArtefactKind.LoneBlock]);
        await Assert.That(found[0].Measure).IsEqualTo(2);
    }

    [Test]
    public async Task A_raised_line_one_block_wide_is_a_ridge_ending_in_spur_tips()
    {
        var found = GroundArtefacts.Find(Ground(12, 9, (x, z) => z == 4 && x is >= 3 and <= 8 ? 11 : 10));
        await Assert.That(Of(found, GroundArtefactKind.Ridge).Sum(artefact => artefact.Cells.Count)).IsEqualTo(4);
        await Assert.That(Of(found, GroundArtefactKind.SpurTip).SelectMany(artefact => artefact.Cells))
            .IsEquivalentTo(new Column[] { (3, 4), (8, 4) });
        await Assert.That(Of(found, GroundArtefactKind.LoneBlock)).IsEmpty();
    }

    [Test]
    public async Task A_notch_cut_one_block_into_an_edge_is_an_indent()
    {
        var found = GroundArtefacts.Find(Ground(12, 12, (x, z) => z < 6 || x == 5 && z == 6 ? 10 : 11));
        await Assert.That(Of(found, GroundArtefactKind.Indent).Single().At).IsEqualTo((5, 6));
    }

    [Test]
    public async Task Only_the_drops_into_it_are_found_against_a_column_that_is_not_ground()
    {
        var surface = Ground(9, 9, (x, z) => x == 4 && z == 4 ? 7 : 10);
        var found = GroundArtefacts.Find(surface, (x, z) => (x, z) != (5, 4));
        await Assert.That(found.Select(artefact => artefact.Kind).Distinct()).IsEquivalentTo([GroundArtefactKind.Lip]);
    }

    [Test]
    public async Task A_knob_on_the_outline_is_a_spur_tip_and_a_notch_in_it_an_indent()
    {
        var surface = Ground(9, 9, (x, z) => (x, z) switch { (0, 4) => 12, (8, 3) => 8, _ => 10 });
        var found = GroundArtefacts.Find(surface);
        await Assert.That(Of(found, GroundArtefactKind.SpurTip).Single().At).IsEqualTo((0, 4));
        await Assert.That(Of(found, GroundArtefactKind.Indent).Single().At).IsEqualTo((8, 3));
        await Assert.That(found.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_terrace_edge_is_straight_from_eight_blocks_along_an_axis()
    {
        var found = GroundArtefacts.Find(Ground(20, 10, (x, z) => z < 5 ? 10 : x is >= 2 and <= 11 ? 11 : 10));
        var edge = Of(found, GroundArtefactKind.StraightEdge).Single();
        await Assert.That(edge.Measure).IsEqualTo(10);
        await Assert.That(edge.MinZ).IsEqualTo(5);
        await Assert.That(edge.MaxZ).IsEqualTo(5);

        var short7 = GroundArtefacts.Find(Ground(20, 10, (x, z) => z >= 5 && x is >= 2 and <= 8 ? 11 : 10));
        await Assert.That(Of(short7, GroundArtefactKind.StraightEdge)).IsEmpty();
    }

    [Test]
    public async Task A_terrace_edge_stays_straight_where_the_ground_below_it_falls_further()
    {
        var found = GroundArtefacts.Find(Ground(20, 10, (x, z) => z >= 5 ? 12 : x < 10 ? 11 : 10));
        await Assert.That(Of(found, GroundArtefactKind.StraightEdge).Max(edge => edge.Measure)).IsEqualTo(20);
    }

    [Test]
    public async Task A_terrace_edge_along_a_diagonal_is_straight_too()
    {
        var found = GroundArtefacts.Find(Ground(16, 16, (x, z) => x + z >= 15 ? 11 : 10));
        await Assert.That(Of(found, GroundArtefactKind.StraightEdge).Max(edge => edge.Cells.Count))
            .IsGreaterThanOrEqualTo(GroundArtefacts.DiagonalRun);
    }

    [Test]
    public async Task Three_equal_treads_of_two_or_more_make_an_even_staircase_and_a_ramp_does_not()
    {
        static int Stairs(int x, int tread) => 10 + Math.Min(x, 30) / tread;
        var even = GroundArtefacts.Find(Ground(30, 4, (x, _) => Stairs(x, 3)));
        await Assert.That(Of(even, GroundArtefactKind.EvenStairs).Single().Measure).IsEqualTo(3);

        var ramp = GroundArtefacts.Find(Ground(30, 4, (x, _) => Stairs(x, 1)));
        await Assert.That(Of(ramp, GroundArtefactKind.EvenStairs)).IsEmpty();

        int[] uneven = [2, 4, 3, 5, 2, 4, 3, 5];
        var starts = uneven.Select((_, index) => uneven.Take(index).Sum()).ToArray();
        var varied = GroundArtefacts.Find(Ground(28, 4, (x, _) => 10 + starts.Count(start => start <= x)));
        await Assert.That(Of(varied, GroundArtefactKind.EvenStairs)).IsEmpty();
    }

    [Test]
    public async Task A_level_plane_tilted_and_rounded_to_blocks_is_an_even_staircase_with_straight_edges()
    {
        var found = GroundArtefacts.Find(Ground(40, 30, (x, _) => 10 + (int)Math.Round(x * 0.5, MidpointRounding.AwayFromZero)));
        await Assert.That(Of(found, GroundArtefactKind.EvenStairs)).IsNotEmpty();
        await Assert.That(Of(found, GroundArtefactKind.StraightEdge)).IsNotEmpty();
    }

    [Test]
    public async Task An_arm_two_blocks_wide_is_a_finger_and_one_four_wide_is_not()
    {
        static Func<int, int, int> Arm(int width) => (x, z) => z < 8 || x >= 8 && x < 8 + width && z < 16 ? 11 : 10;
        var narrow = GroundArtefacts.Find(Ground(24, 24, Arm(2)));
        await Assert.That(Of(narrow, GroundArtefactKind.Finger).Sum(artefact => artefact.Cells.Count)).IsGreaterThan(4);

        var wide = GroundArtefacts.Find(Ground(24, 24, Arm(4)));
        await Assert.That(Of(wide, GroundArtefactKind.Finger)).IsEmpty();
    }

    [Test]
    public async Task The_outline_is_no_edge_of_an_arm()
    {
        var strip = GroundArtefacts.Find(Ground(2, 20, (_, _) => 10));
        await Assert.That(strip).IsEmpty();

        var step = GroundArtefacts.Find(Ground(12, 5, (x, _) => x < 2 ? 11 : 10));
        await Assert.That(Of(step, GroundArtefactKind.Finger)).IsEmpty();
    }

    [Test]
    public async Task A_corner_that_drops_is_a_gully()
    {
        var surface = Ground(9, 9, (_, _) => 10);
        surface[(0, 0)] = 3;
        var gully = Of(GroundArtefacts.Find(surface), GroundArtefactKind.Gully).Single();
        await Assert.That(gully.Cells).IsEquivalentTo(new[] { new Column(0, 0) });
        await Assert.That(gully.Measure).IsEqualTo(7);
    }

    [Test]
    public async Task An_arm_that_runs_out_to_the_outline_is_named_to_its_end()
    {
        var ridge = Of(GroundArtefacts.Find(Ground(9, 9, (x, _) => x == 4 ? 11 : 10)), GroundArtefactKind.Ridge).Single();
        await Assert.That(ridge.Cells.Count).IsEqualTo(9);
    }

    [Test]
    public async Task A_column_higher_along_one_axis_and_lower_along_the_other_is_a_ridge_only()
    {
        var found = GroundArtefacts.Find(Ground(9, 9, (x, z) => (x, z) == (4, 4) ? 10 : x == 4 ? 11 : z == 4 ? 9 : 10));
        await Assert.That(Of(found, GroundArtefactKind.Ridge).Any(ridge => ridge.Cells.Contains((4, 4)))).IsTrue();
        await Assert.That(Of(found, GroundArtefactKind.Trench).Any(trench => trench.Cells.Contains((4, 4)))).IsFalse();
        await Assert.That(Of(found, GroundArtefactKind.Gully).Any(gully => gully.Cells.Contains((4, 4)))).IsFalse();
    }

    [Test]
    public async Task The_middle_of_an_arms_flat_top_belongs_to_the_arm()
    {
        var surface = Ground(24, 24, (x, z) => x + z is >= 21 and <= 23 ? 11 : 10);
        var arm = Of(GroundArtefacts.Find(surface), GroundArtefactKind.Finger).Single();
        await Assert.That(arm.Cells.Contains((11, 11))).IsTrue();
        await Assert.That(arm.Measure).IsEqualTo(1);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task An_arm_that_changes_height_is_found_whole_and_the_block_it_leaves_is_not(bool raised)
    {
        static int Rise(int x, int z) => (x, z) switch
        {
            ( >= 4 and <= 6, >= 10 and <= 12) => 4,
            ( >= 4 and <= 6, 13) or ( >= 4 and <= 5, >= 14 and <= 17) => 3,
            ( >= 4 and <= 5, >= 18 and <= 21) => 2,
            _ => 0,
        };
        var found = GroundArtefacts.Find(Ground(26, 26, (x, z) => 20 + (raised ? Rise(x, z) : -Rise(x, z))));

        var arm = Of(found, raised ? GroundArtefactKind.Finger : GroundArtefactKind.Gully);
        await Assert.That(arm.SelectMany(artefact => artefact.Cells).Order())
            .IsEquivalentTo(new ColumnRect(4, 14, 6, 22).Cells().Order());
        await Assert.That(arm.Max(artefact => artefact.Measure)).IsEqualTo(3);
        await Assert.That(Of(found, raised ? GroundArtefactKind.Gully : GroundArtefactKind.Finger)).IsEmpty();
    }

    [Test]
    public async Task Touching_cells_of_one_kind_are_one_artefact()
    {
        var found = GroundArtefacts.Find(Ground(12, 12, (x, z) => (x, z) is (4, 4) or (5, 5) ? 7 : 10));
        await Assert.That(Of(found, GroundArtefactKind.Hole).Single().Cells.Count).IsEqualTo(2);
    }

    // A hub laid at 12 over z 0..9 meeting a mesh laid at 9 over z 10..19, along x 0..19, with a ramp at x 15..19
    // where the mesh climbs to meet it a block at a time.
    private static (Dictionary<Column, int> Surface, Func<int, int, string?> LaidBy) HubAndMesh()
    {
        var surface = Ground(20, 20, (x, z) => z < 10 ? 12 : x >= 15 ? Math.Max(9, 12 - (z - 9)) : 9);
        return (surface, (_, z) => z < 10 ? "shape hub" : "modifier mesh");
    }

    [Test]
    public async Task A_step_no_walk_takes_between_two_build_steps_is_one_seam_named_by_both()
    {
        var (surface, laidBy) = HubAndMesh();

        var seam = Of(GroundArtefacts.Find(surface, laidBy: laidBy), GroundArtefactKind.UnevenSeam).Single();

        await Assert.That(seam.Cells.Count).IsEqualTo(15);
        await Assert.That((seam.MinX, seam.MaxX, seam.MinZ, seam.MaxZ)).IsEqualTo((0, 14, 9, 9));
        await Assert.That(seam.Measure).IsEqualTo(3);
        await Assert.That(seam.Beside).IsEqualTo("modifier mesh");
    }

    [Test]
    public async Task The_same_step_inside_one_build_step_or_with_no_step_known_is_no_seam()
    {
        var (surface, _) = HubAndMesh();

        await Assert.That(Of(GroundArtefacts.Find(surface, laidBy: (_, _) => "shape hub"), GroundArtefactKind.UnevenSeam)).IsEmpty();
        await Assert.That(Of(GroundArtefacts.Find(surface), GroundArtefactKind.UnevenSeam)).IsEmpty();
    }
}
