using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>Judges stated rectangles by the criteria on size, height and place in a room.</summary>
public static class StatedCheck
{
    /// <summary>A complaint for every criterion a rectangle fails, naming the piece it belongs to.</summary>
    /// <param name="stated">The rectangles; one is asked only what its role is asked.</param>
    /// <param name="mirror">The symmetry of the map, or null where it has none.</param>
    /// <param name="field">The field the finding names, or null.</param>
    /// <param name="rules">What the map states of the rules, or null.</param>
    public static Findings Of(IEnumerable<StatedRect> stated, Fold? mirror = null, string? field = null, IReadOnlyList<StatedRule>? rules = null)
    {
        var space = new Space(new WorldProvenance(), Mirror: mirror, Layout: new StatedLayout([.. stated])) { Rules = rules };
        return new Findings(new[] { SizeCriteria.All, HeightCriteria.All, RoomPlaceCriteria.All }.SelectMany(list => list)
            .SelectMany(criterion => Judge.Ask(space, criterion)).Where(judgement => !judgement.Met)
            .Select(judgement => judgement.Raised() with { Field = field, Subjects = judgement.Subject.Part is { } name ? [name] : null }));
    }

    /// <summary>Each time a criterion fails, with the indexes of the rectangle judged and the one it is measured to.</summary>
    /// <param name="criterion">The criterion asked.</param>
    /// <param name="stated">The rectangles.</param>
    /// <param name="rules">What the map states of the rules, or null.</param>
    public static IEnumerable<(Judgement Judgement, int At, int? Against)> Broken(Criterion criterion, IReadOnlyList<StatedRect> stated, IReadOnlyList<StatedRule>? rules = null)
    {
        var space = new Space(new WorldProvenance(), Layout: new StatedLayout(stated)) { Rules = rules };
        return Judge.Ask(space, criterion).Where(judgement => !judgement.Met)
            .Select(judgement => (judgement, judgement.Subject.Number!.Value, judgement.Against?.Number));
    }

    /// <summary>What keeps a rectangle from being built by one criterion, or null where it may be.</summary>
    /// <param name="criterion">The criterion asked.</param>
    /// <param name="stated">The rectangle.</param>
    /// <param name="ground">The first air course over each column of ground, or null.</param>
    /// <param name="rules">What the map states of the rules, or null.</param>
    public static Finding? Declines(Criterion criterion, StatedRect stated, IReadOnlyDictionary<Column, int>? ground = null, IReadOnlyList<StatedRule>? rules = null)
    {
        var space = new Space(new WorldProvenance(), Surface: ground, Layout: new StatedLayout([stated])) { Rules = rules };
        return Judge.Ask(space, criterion).Where(judgement => !judgement.Met)
            .Select(judgement => judgement.Raised(stands: false) with { Subjects = judgement.Subject.Part is { } name ? [name] : null }).FirstOrDefault();
    }
}
