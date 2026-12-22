using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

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
        if (!remarks.Any(remark => remark.Rule == finding.Rule && remark.SubjectIds.SequenceEqual(finding.SubjectIds)))
            remarks.Add(finding with { Severity = Severity.Complaint });
        return false;
    }

    /// <summary>What the map holds a cell for, in words.</summary>
    public static string KeptFor(KeepOut keptFor) => keptFor switch
    {
        KeepOut.Spawn => "a cell kept clear for a spawn",
        KeepOut.WoolRoom => "a cell kept clear for a wool room",
        KeepOut.Structure => "a cell kept clear for a structure",
        KeepOut.Approach => "a cell kept clear in front of a door",
        KeepOut.Thing => "a cell a thing stands on",
        KeepOut.Beside => "a cell within the spacing of built ground",
        _ => "a cell of built ground",
    };

    /// <summary>What already holds a cell, in words.</summary>
    public static string HeldBy((ClaimKind Kind, string Owner)? claim) => claim is not { } held
        ? "a cell another prop claims"
        : held.Kind switch
        {
            ClaimKind.Fluid => $"a cell fluid '{held.Owner}' claims",
            ClaimKind.Paving => $"a cell road '{held.Owner}' claims",
            ClaimKind.Structure => $"a cell building '{held.Owner}' claims",
            ClaimKind.Tree => $"a cell tree '{held.Owner}' claims",
            _ => $"a cell prop '{held.Owner}' claims",
        };

    /// <summary>A decline for each prop that names a layer without ground.</summary>
    public static IEnumerable<Finding> Stranded(DressingContext context) => context.Props.Where(context.Strands).Select(prop =>
        new Finding(DressingRules.NoSuchLayer, $"prop '{prop.Id}' names layer '{prop.Layer}', which has no ground",
            Severity.Decline, Subjects: [prop.Id]));
}
