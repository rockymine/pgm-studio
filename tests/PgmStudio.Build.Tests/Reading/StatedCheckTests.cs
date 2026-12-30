using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Tests;

/// <summary>Each criterion on a stated size, height or place, at its limit and one step past it.</summary>
public sealed class StatedCheckTests
{
    private static StatedRect Rect(string role, int width, int depth, double foot = 0, double top = 0) =>
        new(role, ColumnRect.FromSize(0, 0, width, depth), Name: "it", Foot: foot, Top: top);

    private static async Task Breaks(string? rule, params StatedRect[] stated)
    {
        var found = StatedCheck.Of(stated, new Fold(FoldMode.MirrorX, 100, 0));
        await Assert.That(found.Select(finding => (finding.Key, finding.Severity))).IsEquivalentTo(rule is null ? [] : new[] { (rule, (Severity?)Severity.Complaint) });
        await Assert.That(found.SelectMany(finding => finding.Subjects ?? []).Distinct()).IsEquivalentTo(rule is null ? [] : new[] { "it" });
    }

    [Test]
    [Arguments(LayoutRoles.Wing, 5, 9, null)]
    [Arguments(LayoutRoles.Wing, 4, 9, HousePieceRules.WingShape)]
    [Arguments(LayoutRoles.RoomPlan, 9, 5, null)]
    [Arguments(LayoutRoles.RoomPlan, 9, 4, RoomFrameRules.FootprintTooSmall)]
    [Arguments(LayoutRoles.RoomWing, 4, 9, RoomFrameRules.FootprintTooSmall)]
    [Arguments(LayoutRoles.HouseGround, 12, 16, null)]
    [Arguments(LayoutRoles.HouseGround, 1, 193, HousePieceRules.PastCap)]
    [Arguments(LayoutRoles.RoomBuilding, 20, 20, null)]
    [Arguments(LayoutRoles.RoomBuilding, 8, 21, LayoutRules.BuildingFootprint)]
    [Arguments(LayoutRoles.RoomRegion, 30, 20, null)]
    [Arguments(LayoutRoles.RoomRegion, 21, 21, LayoutRules.RoomRegionSize)]
    [Arguments(LayoutRoles.RoomRegion, 31, 5, LayoutRules.RoomRegionSize)]
    public async Task A_size_over_the_plan_is_held_to_its_limit(string role, int width, int depth, string? rule) =>
        await Breaks(rule, Rect(role, width, depth));

    [Test]
    [Arguments(LayoutRoles.MonumentBody, 4, 0, 4, null)]
    [Arguments(LayoutRoles.MonumentBody, 1, 0, 5, ObjectiveRules.LargerThanThePresets)]
    [Arguments(LayoutRoles.CoreLava, 2, 0, 5, null)]
    [Arguments(LayoutRoles.CoreLava, 6, 0, 5, ObjectiveRules.Casing)]
    [Arguments(LayoutRoles.CoreLava, 3, 0, 1, ObjectiveRules.Casing)]
    [Arguments(LayoutRoles.GoalBody, 3, 12, 15, null)]
    [Arguments(LayoutRoles.GoalBody, 3, 13, 16, ObjectiveRules.FloatCap)]
    [Arguments(LayoutRoles.DoorOpening, 1, 0, 2, null)]
    [Arguments(LayoutRoles.DoorOpening, 1, 0, 1.5, HouseStyleRules.DoorClearance)]
    [Arguments(LayoutRoles.RoomShell, 6, 0, 20, null)]
    [Arguments(LayoutRoles.RoomShell, 6, 0, 21, RoomFrameRules.ShellOverCeiling)]
    public async Task A_height_is_held_to_its_limit(string role, int side, double foot, double top, string? rule) =>
        await Breaks(rule, Rect(role, side, side, foot, top));

    [Test]
    [Arguments(6, null)]
    [Arguments(5, HouseStyleRules.PorchHeadroom)]
    public async Task The_wall_of_a_house_reaches_the_roof_of_its_porch(int courses, string? rule) =>
        await Breaks(rule, Rect(LayoutRoles.HouseWall, 3, 3, top: courses), Rect(LayoutRoles.PorchRoof, 3, 3, top: 6));

    [Test]
    [Arguments(5, null)]
    [Arguments(5.5, LayoutRules.SpawnAtBack)]
    public async Task A_spawn_stands_at_the_back_of_its_region(double x, string? rule) =>
        await Breaks(rule, Rect(LayoutRoles.RoomRegion, 10, 6), Rect(LayoutRoles.SpawnPlace, 1, 1) with { At = (x, 3) });

    [Test]
    public async Task A_spawn_in_front_of_the_middle_is_told_along_which_side_the_middle_is_taken()
    {
        var found = StatedCheck.Of([Rect(LayoutRoles.RoomRegion, 10, 6), Rect(LayoutRoles.SpawnPlace, 1, 1) with { At = (5.5, 3) }], new Fold(FoldMode.MirrorX, 100, 0));
        await Assert.That(found.Single().Message).Contains("0.5 blocks in front of the middle of the room region, which is taken along its longer side at x 5");
    }

    [Test]
    [Arguments(1, null)]
    [Arguments(0, RoomFrameRules.PadClearance)]
    public async Task A_pad_keeps_off_the_walls_of_its_room(int x, string? rule) =>
        await Breaks(rule, Rect(LayoutRoles.RoomInside, 6, 6), new StatedRect(LayoutRoles.RoomPad, ColumnRect.FromSize(x, 2, 2, 2), Name: "it"));

    [Test]
    public async Task A_piece_is_measured_to_the_region_of_its_own_name()
    {
        var near = new StatedRect(LayoutRoles.RoomRegion, ColumnRect.FromSize(0, 0, 10, 6), Name: "other");
        await Breaks(null, near, Rect(LayoutRoles.SpawnPlace, 1, 1) with { At = (9, 3) });
    }
}
