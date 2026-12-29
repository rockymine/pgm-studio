using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>A place in a plan where the ridge of a wing runs into the side of its hall.</summary>
/// <param name="Hall">The index of the wing whose ridge runs along the seam.</param>
/// <param name="Wing">The index of the wing whose ridge runs into it.</param>
/// <param name="Edge">The stretch of the wing's side the hall abuts.</param>
public readonly record struct WingJoint(int Hall, int Wing, EdgeSpan Edge);

/// <summary>The joints of a house's plan, judged as <see cref="JointCriteria"/> on the wings it states.</summary>
public static class WingJoints
{
    /// <summary>A complaint for every pair of wings that fails a criterion, in the order of the pairs.</summary>
    public static Findings Check(BuildingPlan plan, IReadOnlyList<StatedRule>? rules = null) => new(Failing(plan, rules).Select(failed =>
        failed.Judgement.Raised() with { Field = "wings", Subjects = [$"{failed.First}", $"{failed.Second}"] }));

    /// <summary>Every joint where a wing meets its hall, however long the wing, in the order of the pairs.</summary>
    public static IReadOnlyList<WingJoint> Of(BuildingPlan plan)
    {
        var failing = Failing(plan).Select(failed => (failed.First, failed.Second)).ToHashSet();
        return
        [
            .. RectLayout.Read([.. plan.Wings.Select(wing => wing.Rect)]).Joints.Where(joint => !failing.Contains((joint.A, joint.B)))
                .Select(joint => plan.Wings[joint.A].RidgeAlongX == joint.Shared.Side.AlongX()
                    ? new WingJoint(joint.A, joint.B, joint.Shared with { Side = joint.Shared.Side.Opposite() })
                    : new WingJoint(joint.B, joint.A, joint.Shared)),
        ];
    }

    /// <summary>The joint at one of a wing's gable ends, or null where no hall lies past it.</summary>
    public static WingJoint? Past(IReadOnlyList<WingJoint> joints, int wing, Side end) =>
        joints.Where(joint => joint.Wing == wing && joint.Edge.Side == end).Select(joint => (WingJoint?)joint).FirstOrDefault();

    /// <summary>A wing's columns carried on over every hall at its gable ends, to the far wall.</summary>
    public static ColumnRect Across(BuildingPlan plan, int wing) => plan.Wings[wing].GableEnds.Aggregate(plan.Wings[wing].Rect, (reached, end) =>
        Past(plan.Joints, wing, end) is { } joint
            ? reached.Around(reached.Strip(end, Math.Max(0, -reached.InFrom(end, plan.Wings[joint.Hall].Rect.Strip(end, -1).Centre)))) : reached);

    private static IReadOnlyList<(int First, int Second, Judgement Judgement)> Failing(BuildingPlan plan, IReadOnlyList<StatedRule>? rules = null)
    {
        if (plan.Wings.Count < 2) return [];
        var space = new Space(new WorldProvenance(), Layout: new StatedLayout(
            [.. plan.Wings.Select(wing => new StatedRect(LayoutRoles.Wing, wing.Rect, wing.RidgeAlongX))])) { Rules = rules };
        return
        [
            .. JointCriteria.All.SelectMany(criterion => Judge.Ask(space, criterion)).Where(judgement => !judgement.Met)
                .Select(judgement => (One: judgement.Subject.Number!.Value, Other: judgement.Against!.Value.Number!.Value, judgement))
                .Select(pair => (Math.Min(pair.One, pair.Other), Math.Max(pair.One, pair.Other), pair.judgement))
                .OrderBy(pair => pair.Item1).ThenBy(pair => pair.Item2),
        ];
    }
}
