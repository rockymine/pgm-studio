using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Asks a piece's criteria on the build with the piece in it, before a block is laid.</summary>
public static class Asking
{
    /// <summary>What keeps the images of one piece from being laid, or null where they may be.</summary>
    /// <param name="space">The build so far.</param>
    /// <param name="images">Each image with the step that lays it.</param>
    /// <param name="remarks">Takes every criterion the images fail that keeps nothing out.</param>
    public static Finding? Stops(Space space, IReadOnlyList<(Piece Piece, BuildStep Step)> images, List<Finding> remarks)
    {
        var standing = space with { Record = space.Record.With(images) };
        var said = new List<Finding>();
        foreach (var judgement in images.SelectMany(image => CriteriaCatalogue.AtPlacement(standing, image.Piece)))
        {
            var finding = judgement.Raised(stands: false);
            if (finding.Severity == Severity.Decline && RulePolicy.Enforces(finding.Rule)) return finding;
            if (!said.Any(before => before.Key == finding.Key)) said.Add(judgement.Raised());
        }
        if (Loses(space.Record, images) is { } lost) return lost;
        remarks.AddRange(said);
        return null;
    }

    /// <summary>What keeps a prop from being laid that loses most of its blocks to cells others keep clear, or null.</summary>
    /// <param name="record">The record so far.</param>
    /// <param name="images">Each image with the step that lays it.</param>
    public static Finding? Loses(WorldProvenance record, IReadOnlyList<(Piece Piece, BuildStep Step)> images)
    {
        var cleared = images.SelectMany(image => record.ClearedAfter(image.Step, image.Piece.Parent)).ToList();
        if (cleared.Count == 0) return null;
        return Judge.Ask(new Space(record.With(images, cleared)), LossCriteria.PropKeepsItsBlocks)
            .Where(judgement => !judgement.Met && images.Any(image => image.Piece.Id == judgement.Subject.Piece))
            .Select(judgement => judgement.Raised(stands: false)).FirstOrDefault();
    }
}
