using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>Asks a piece's criteria on the build with the piece in it, before a block is laid.</summary>
public static class Asking
{
    /// <summary>What keeps the images of one piece from being laid, or null where they may be.</summary>
    /// <param name="space">The build so far.</param>
    /// <param name="images">Each image with the step that lays it.</param>
    /// <param name="remarks">Takes every criterion the images fail that keeps nothing out.</param>
    /// <param name="among">The only criteria asked, or null for all of them.</param>
    public static Finding? Stops(Space space, IReadOnlyList<(Piece Piece, BuildStep Step)> images, List<Finding> remarks, IReadOnlyList<Criterion>? among = null)
    {
        var standing = space with { Record = space.Record.With(images) };
        return First(images.SelectMany(image => CriteriaCatalogue.AtPlacement(standing, image.Piece, among)), remarks);
    }

    /// <summary>What keeps a piece from being laid over the blocks it loses to other pieces, or null.</summary>
    /// <param name="record">The record so far.</param>
    /// <param name="images">Each image with the step that lays every block of it.</param>
    /// <param name="kept">The steps in which other pieces keep what stands there.</param>
    /// <param name="remarks">Takes every criterion the images fail that keeps nothing out.</param>
    /// <param name="among">The criteria asked, or null for those on what a piece loses.</param>
    public static Finding? Loses(WorldProvenance record, IReadOnlyList<(Piece Piece, BuildStep Step)> images, IReadOnlyList<BuildStep> kept, List<Finding> remarks, IReadOnlyList<Criterion>? among = null)
    {
        List<BuildStep> after = [.. kept, .. images.SelectMany(image => record.ClearedAfter(image.Step, image.Piece.Parent))];
        if (after.Count == 0) return null;
        var space = new Space(new WorldProvenance().With(images, after));
        return First((among ?? LossCriteria.OfPieces).SelectMany(criterion => Judge.Ask(space, criterion)).Where(judgement => !judgement.Met), remarks);
    }

    private static Finding? First(IEnumerable<Judgement> failed, List<Finding> remarks)
    {
        var said = new List<Finding>();
        foreach (var judgement in failed.Where(judgement => judgement.Criterion.Verdict is not null).Select(judgement => judgement with { Step = null }))
        {
            var finding = judgement.Raised(stands: false);
            if (finding.Severity == Severity.Decline && (finding.Rule is null || RulePolicy.Enforces(finding.Rule))) return finding;
            if (!said.Any(before => before.Key == finding.Key && before.SubjectIds.SequenceEqual(finding.SubjectIds))) said.Add(judgement.Raised());
        }
        remarks.AddRange(said);
        return null;
    }
}
