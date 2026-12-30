using PgmStudio.Build.Recipes.Markers;
using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Tests;

/// <summary>The sky marker of a goal sits on the middle of it, and the markers of a mirrored board hang over images of each other.</summary>
public sealed class MarkerImageTests
{
    private static readonly FoldMode[] Modes =
        [FoldMode.Rot180, FoldMode.Rot90, FoldMode.MirrorX, FoldMode.MirrorZ, FoldMode.MirrorD1, FoldMode.MirrorD2];

    public static IEnumerable<(FoldMode Mode, int Width, int Depth)> Cases() =>
        from mode in Modes from size in new[] { (4, 4), (4, 5), (5, 4), (5, 5) } select (mode, size.Item1, size.Item2);

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Goals_stated_for_every_team_are_marked_as_images_of_each_other(FoldMode mode, int width, int depth)
    {
        var fold = new Fold(mode, 0, 0);
        var goals = Enumerable.Range(0, fold.Order).Select(k => fold.Image(ColumnRect.FromSize(12, 31, width, depth), k)).ToList();

        var markers = goals.Select(goal => Columns(MarkerSeat.Over(goal))).ToList();

        await Assert.That((markers[0].Width, markers[0].Depth)).IsEqualTo((width % 2 == 0 ? 4 : 3, depth % 2 == 0 ? 4 : 3));
        await Assert.That(markers[0].Centre).IsEqualTo(goals[0].Centre);
        foreach (var k in Enumerable.Range(0, fold.Order)) await Assert.That(markers[k]).IsEqualTo(fold.Image(markers[0], k));
    }

    [Test]
    [Arguments(FoldMode.Rot180, -3, -3, 6, 6)]
    [Arguments(FoldMode.Rot180, -3, -2, 6, 5, 0.5)]
    [Arguments(FoldMode.Rot90, -3, -3, 6, 6)]
    [Arguments(FoldMode.MirrorX, -3, 20, 6, 6)]
    [Arguments(FoldMode.MirrorX, -3, 20, 6, 5)]
    [Arguments(FoldMode.MirrorZ, 20, -3, 5, 6)]
    [Arguments(FoldMode.MirrorD1, 10, 10, 6, 6)]
    [Arguments(FoldMode.MirrorD2, 10, -16, 6, 6)]
    public async Task A_goal_that_is_its_own_image_has_a_marker_that_is_its_own_image(FoldMode mode, int minX, int minZ, int width, int depth, double centreZ = 0)
    {
        var fold = new Fold(mode, 0, centreZ);
        var goal = ColumnRect.FromSize(minX, minZ, width, depth);

        var marker = Columns(MarkerSeat.Over(goal));

        await Assert.That((marker.Width, marker.Depth)).IsEqualTo((width % 2 == 0 ? 4 : 3, depth % 2 == 0 ? 4 : 3));
        await Assert.That(marker.Centre).IsEqualTo(goal.Centre);
        foreach (var k in Enumerable.Range(1, fold.Order - 1).Where(k => fold.Image(goal, k) == goal)) await Assert.That(fold.Image(marker, k)).IsEqualTo(marker);
    }

    private static ColumnRect Columns(MarkerSeat seat) =>
        ColumnRect.Around(MarkerRecipe.Build(new MarkerSettings("red", seat.Width, seat.Depth)).Footprint.Select(new Frame(seat.Middle).ToMap));
}
