using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The answers the placing of props gives, and whether each turns a prop away.</summary>
public static class PropAnswers
{
    /// <summary>The answer that a prop is not placed.</summary>
    public static Finding Declined(string rule, string id, string kind, string what) =>
        new(rule, $"{kind} '{id}' {what}", Severity.Decline, Subjects: [id]);

    /// <summary>Whether <paramref name="finding"/> turns a prop away; a rule not enforced adds one complaint to <paramref name="remarks"/>.</summary>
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

    /// <summary>A decline for each prop that names a layer without ground.</summary>
    public static IEnumerable<Finding> Stranded(DressingContext context) => context.Props.Where(context.Strands).Select(prop =>
        new Finding(DressingRules.NoSuchLayer, $"prop '{prop.Id}' names layer '{prop.Layer}', which has no ground",
            Severity.Decline, Subjects: [prop.Id]));
}
