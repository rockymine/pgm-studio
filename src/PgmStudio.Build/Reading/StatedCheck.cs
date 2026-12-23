using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>Judges stated rectangles by the criteria on size, height and place in a room.</summary>
public static class StatedCheck
{
    /// <summary>A complaint for every criterion a rectangle fails, naming the thing it belongs to.</summary>
    /// <param name="stated">The rectangles; one is asked only what its role is asked.</param>
    /// <param name="mirror">The symmetry of the map, or null where it has none.</param>
    /// <param name="field">The field the finding names, or null.</param>
    public static Findings Of(IEnumerable<StatedRect> stated, Fold? mirror = null, string? field = null)
    {
        var space = new Space(new WorldProvenance(), Mirror: mirror, Layout: new StatedLayout([.. stated]));
        return new Findings(new[] { SizeCriteria.All, HeightCriteria.All, RoomPlaceCriteria.All }.SelectMany(list => list)
            .SelectMany(criterion => Judge.Ask(space, criterion)).Where(judgement => !judgement.Met)
            .Select(judgement => judgement.Raised() with { Field = field, Subjects = judgement.Subject.Part is { } name ? [name] : null }));
    }

    /// <summary>What keeps a rectangle from being built by one criterion, or null where it may be.</summary>
    /// <param name="criterion">The criterion asked.</param>
    /// <param name="stated">The rectangle.</param>
    /// <param name="ground">The first air course over each column of ground, or null.</param>
    public static Finding? Declines(Criterion criterion, StatedRect stated, IReadOnlyDictionary<(int X, int Z), int>? ground = null)
    {
        var space = new Space(new WorldProvenance(), Surface: ground, Layout: new StatedLayout([stated]));
        return Judge.Ask(space, criterion).Where(judgement => !judgement.Met)
            .Select(judgement => judgement.Raised(stands: false) with { Subjects = judgement.Subject.Part is { } name ? [name] : null }).FirstOrDefault();
    }
}
