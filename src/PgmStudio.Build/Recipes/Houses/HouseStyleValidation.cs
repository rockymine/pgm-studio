using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>What is wrong with the form of a house, wherever it stands.</summary>
public static class HouseStyleValidation
{
    private const int PorchClearance = 2;

    /// <summary>Every fault its own sizes and parts can name.</summary>
    public static Findings Check(HouseStyle style)
    {
        if (FieldCheck.Of(HouseStyleFields.Sizes, style) is { Refuses: true } sizes) return sizes;
        List<Finding> findings = [.. CheckRoofForm(style.Roof.Form, "roof.form")];
        if (style.Porch is { } porch) findings.AddRange(CheckRoofForm(porch.Roof, "porch.roof"));
        findings.AddRange(DoorHeight(style.Doorway));
        findings.AddRange(PorchHeight(style));
        findings.AddRange(Footing(style.Foundation));
        findings.AddRange(OnStilts(style));
        findings.AddRange(BeamsOnPosts(style));
        return findings;
    }

    /// <summary>What is wrong with the roof form stated at a path.</summary>
    public static Findings CheckRoofForm(RoofForm form, string field) =>
        FieldCheck.Of(HouseStyleFields.Form, new PartAt<RoofForm>(field, form));

    private static Findings DoorHeight(Doorway doorway) => StatedCheck.Of(
        [new StatedRect(LayoutRoles.DoorOpening, ColumnRect.FromSize(0, 0, 1, 1), Top: (double)doorway.Clearance)], field: "doorway.height");

    private static Findings PorchHeight(HouseStyle style)
    {
        if (style.Porch is not { Depth: > 0 } porch) return Findings.None;
        var plan = ColumnRect.FromSize(0, 0, porch.Depth, porch.Depth);
        return StatedCheck.Of(
        [
            new StatedRect(LayoutRoles.HouseWall, plan, Top: style.WallCourses),
            new StatedRect(LayoutRoles.PorchRoof, plan, Top: style.Doorway.Height + PorchClearance + style.PorchCanopyRise()),
        ], field: "porch");
    }

    private static IEnumerable<Finding> Footing(Foundation foundation)
    {
        if (foundation.Footing)
            yield return new Finding(HouseStyleRules.Footing, "the foundation of the house has a footing", Severity.Complaint, Field: "foundation.footing");
    }

    private static IEnumerable<Finding> OnStilts(HouseStyle style)
    {
        var courses = Math.Max(1, style.Doorway.Height);
        if (style.Storeys[0].Open is not { } open || !Enumerable.Range(1, courses).All(open.Holds)) yield break;
        var across = $"across the {Wording.Count(courses, "course")} of its doorway";
        if (style.Doorway.Head.Form != DoorHeadForm.None)
            yield return new Finding(HouseStyleRules.DoorWithoutWall,
                $"the ground storey of the house has no wall {across}, which has a door head", Severity.Complaint, Field: "doorway.head.form");
        if (style.Foundation.Depth > 0)
            yield return new Finding(HouseStyleRules.StiltFloor,
                $"the ground storey of the house is open {across} and stands on a plate", Severity.Complaint, Field: "foundation.depth");
    }

    private static IEnumerable<Finding> BeamsOnPosts(HouseStyle style) =>
        style.Beams <= 0 ? [] : style.Storeys.Index().SkipLast(1).Where(storey => !storey.Item.Posts).Select(storey =>
            new Finding(HouseStyleRules.BeamsWithoutPosts, $"storey {storey.Index} of the house has beam ends and no posts at its corners",
                Severity.Complaint, Field: $"storeys[{storey.Index}].posts"));
}
