using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The answers the placing of pieces gives, and whether each turns a piece away.</summary>
public static class PieceAnswers
{
    /// <summary>The answer that a piece is not placed.</summary>
    public static Finding Declined(string rule, string id, string kind, string what) =>
        new(rule, $"{kind} '{id}' {what}", Severity.Decline, Subjects: [id]);

    /// <summary>Whether <paramref name="finding"/> turns a piece away; a rule not enforced adds one complaint to <paramref name="remarks"/>.</summary>
    public static bool TurnsAway(Finding finding, List<Finding> remarks, out Finding? decline)
    {
        if (RulePolicy.Enforces(finding.Rule))
        {
            decline = finding;
            return true;
        }
        decline = null;
        if (!remarks.Any(remark => remark.Key == finding.Key && remark.SubjectIds.SequenceEqual(finding.SubjectIds)))
            remarks.Add(finding with { Severity = Severity.Complaint });
        return false;
    }

    /// <summary>A decline for each piece that names a layer without ground.</summary>
    public static IEnumerable<Finding> Stranded(BuildSite site) => site.Map.Options.Pieces.Where(site.Strands).Select(piece =>
        new Finding(DressingRules.NoSuchLayer, $"piece '{piece.Id}' names layer '{piece.Layer}', which has no ground",
            Severity.Decline, Subjects: [piece.Id]));
}
