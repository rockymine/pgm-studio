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

    /// <summary>A complaint for each copied body with a vine side that has no block behind it.</summary>
    public static IEnumerable<Finding> UnheldFaces(IReadOnlyList<PlacedProp> props)
    {
        var bodies = props.OfType<TreeProp>().Where(tree => tree.Style.Form == TreeForm.Copied)
            .Select(tree => (Key: tree.StyleKey, What: "copied body", Cells: tree.Style.BodyCells.ToList()))
            .Concat(props.OfType<SchematicProp>()
                .Select(made => (Key: made.StyleKey, What: "schematic", Cells: made.Style.BodyCells.ToList())));
        foreach (var (key, what, cells) in bodies.DistinctBy(body => body.Key, StringComparer.Ordinal))
        {
            var body = cells.ToDictionary(cell => (new Column(cell.X, cell.Z), cell.Y), cell => (cell.Id, cell.Data));
            var unheld = cells.Where(cell => cell.Id == Blocks.Vine)
                .SelectMany(cell => VineFaces.Where(face => (cell.Data & face.Bit) != 0
                        && !body.ContainsKey((new Column(cell.X, cell.Z).Shifted(face.Dx, face.Dz), cell.Y))
                        && !(body.TryGetValue((new Column(cell.X, cell.Z), cell.Y + 1), out var over) && over.Id == Blocks.Vine && (over.Data & face.Bit) != 0))
                    .Select(_ => (cell.X, cell.Y, cell.Z))).ToList();
            if (unheld.Count > 0)
                yield return new Finding(DressingRules.UnheldFace,
                    $"the {what} '{key}' has {Wording.Count(unheld.Count, "vine side", "vine sides")} with no "
                    + $"block behind them, first at ({unheld[0].X}, {unheld[0].Y}, {unheld[0].Z})",
                    Severity.Complaint, Subjects: [key]);
        }
    }

    // Minecraft 1.8: each bit of a vine's data names one side it clings to.
    private static readonly (int Bit, int Dx, int Dz)[] VineFaces =
        [(1, 0, 1), (2, -1, 0), (4, 0, -1), (8, 1, 0)];
}
