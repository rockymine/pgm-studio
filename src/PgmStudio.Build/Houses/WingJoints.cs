using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Houses;

/// <summary>A joint of a plan that every criterion of <see cref="JointCriteria"/> meets.</summary>
/// <param name="Hall">The index of the wing whose ridge runs along the shared edge.</param>
/// <param name="Wing">The index of the wing whose ridge runs into it.</param>
/// <param name="Edge">The stretch of the wing's side the hall abuts.</param>
public readonly record struct WingJoint(int Hall, int Wing, EdgeSpan Edge)
{
    /// <summary>The end of the wing the hall lies past: −1 its low gable end, +1 its high one.</summary>
    public int Toward => Edge.Side.Positive() ? 1 : -1;
}

/// <summary>The joints of a house's plan, judged as <see cref="JointCriteria"/> on the wings it states.</summary>
public static class WingJoints
{
    /// <summary>A complaint for every pair of wings that fails a criterion, in the order of the pairs.</summary>
    public static Findings Check(BuildingPlan plan) => new(Failing(plan).Select(failed =>
        failed.Judgement.Raised() with { Field = "wings", Subjects = [$"{failed.First}", $"{failed.Second}"] }));

    /// <summary>Every joint where a wing meets its hall, in the order of the pairs.</summary>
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
    /// <param name="joints">A plan's joints, as <see cref="Of"/> answers them.</param>
    /// <param name="wing">The index of the wing whose end is asked about.</param>
    /// <param name="step">−1 for its low gable end, +1 for its high one.</param>
    public static WingJoint? Past(IReadOnlyList<WingJoint> joints, int wing, int step)
    {
        foreach (var joint in joints)
            if (joint.Wing == wing && joint.Toward == step) return joint;
        return null;
    }

    private static IReadOnlyList<(int First, int Second, Judgement Judgement)> Failing(BuildingPlan plan)
    {
        if (plan.Wings.Count < 2) return [];
        var space = new Space(new WorldProvenance(), Layout: new StatedLayout(
            [.. plan.Wings.Select(wing => new StatedRect(LayoutRoles.Wing, wing.Rect, wing.RidgeAlongX))]));
        return
        [
            .. JointCriteria.All.SelectMany(criterion => Judge.Ask(space, criterion)).Where(judgement => !judgement.Met)
                .Select(judgement => (One: judgement.Subject.Number!.Value, Other: judgement.Against!.Value.Number!.Value, judgement))
                .Select(pair => (Math.Min(pair.One, pair.Other), Math.Max(pair.One, pair.Other), pair.judgement))
                .OrderBy(pair => pair.Item1).ThenBy(pair => pair.Item2),
        ];
    }
}
