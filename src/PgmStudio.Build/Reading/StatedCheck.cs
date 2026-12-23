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
}
