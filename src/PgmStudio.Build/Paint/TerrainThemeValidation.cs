using PgmStudio.Build.Reading;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Paint;

/// <summary>The terrain-paint rule ids <see cref="TerrainThemeValidation"/> cites — stable names for what a
/// finding about a theme is about, the way <c>HS*</c> names a house-style fault.</summary>
public static class TerrainThemeRules
{
    /// <summary>A band, stop or side of a pattern has no material.</summary>
    /// <remarks>Add a <c>material</c> to the <c>bands</c> entry or the <c>stack</c> entry the finding names. Set
    /// the <c>stops</c> entry the finding names to a block or a pattern.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Theme, RuleConcern.Terrain, Stops = RuleStop.Read,
        Name = "material missing", Group = CriteriaGroups.Ground,
        RefusesAt = [RuleMoments.Request, RuleMoments.List])]
    public const string MaterialMissing = "PT2";

    /// <summary>A sampled pattern's period is less than 2 blocks.</summary>
    /// <remarks>Set the <c>cellSize</c> of a <c>cell</c> or <c>voronoi</c> pattern to at least 2 blocks. Set the
    /// <c>scale</c> of a <c>noise</c>, <c>turbulence</c> or <c>electric</c> pattern to at least 2 blocks.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Theme, RuleConcern.Terrain,
        Name = "pattern too fine", Group = CriteriaGroups.Ground)]
    public const string BrushTooFine = "PT3";

    /// <summary>The rise of a sampled pattern on a face of the ground is less than 1 block.</summary>
    /// <remarks>Either set the <c>rise</c> of the pattern to at least 1 block, or change the <c>kind</c> of the
    /// pattern to <c>solid</c> or <c>checker</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Theme, RuleConcern.Terrain,
        Name = "flat pattern on a face", Group = CriteriaGroups.Ground)]
    public const string FlatFieldOnAFace = "PT4";

    /// <summary>A paint rule's <c>outline.of</c> names a modifier or a map place that does not exist, or an id that 2 of
    /// them have.</summary>
    /// <remarks>Either set the rule's <c>outline.of</c> to an id the map has once, or delete the <c>outline</c> from
    /// the <c>paint</c> entry.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Theme, RuleConcern.Terrain,
        Name = "paint rule of nothing", Group = CriteriaGroups.Ground)]
    public const string HeldToNothing = "PT7";

    /// <summary>Grass, podzol, mycelium or farmland of the ground lay under a full block of a piece, and the build
    /// turned it to dirt.</summary>
    /// <remarks>Change the rule that paints the top of the ground under the pieces the finding names to a
    /// material without grass, only where dirt is unwanted.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Theme, RuleConcern.Terrain, RuleConcern.World,
        Name = "grass turned to dirt", Group = CriteriaGroups.Blocks, Verdict = Verdicts.Report)]
    public const string GrassTurnedToDirt = "PT8";

    /// <summary>The finest period a sampled pattern may vary over, in blocks — <see cref="BrushTooFine"/>'s
    /// one number (author).</summary>
    public const int BrushFloor = 2;
}

/// <summary>What a terrain material cannot do, whatever ground it is painted on.</summary>
public static class TerrainThemeValidation
{
    private static readonly IReadOnlyList<FieldRow<(TerrainMaterial Material, string Path)>> Rows =
    [
        new FieldRow<(TerrainMaterial Material, string Path), object?>("material", "every entry of a pattern", "material",
            TerrainThemeRules.MaterialMissing, Severity.Refusal, new AnyValue(),
            stated => Nodes(stated.Material, stated.Path).Select(node => new FieldPlace<object?>(node.Path, node.Material, $"the entry at `{node.Path}`")), MustState: true),
    ];

    /// <summary>Every fault of a material.</summary>
    /// <param name="material">The material.</param>
    /// <param name="path">Where it is stated.</param>
    /// <param name="onAFace">Whether it paints the side of the ground.</param>
    public static Findings Check(TerrainMaterial material, string path, bool onAFace)
    {
        var findings = new List<Finding>(FieldCheck.Of(Rows, (material, path)));
        CheckBrush(path, material, findings);
        if (onAFace) CheckRise(path, material, findings);
        return findings;
    }

    private static void CheckRise(string path, TerrainMaterial? material, List<Finding> findings)
    {
        if (material is null) return;

        if (material.Sampled() is { Rise: <= 0 } field)
            findings.Add(new Finding(TerrainThemeRules.FlatFieldOnAFace,
                $"the pattern at `{path}` has a rise of {field.Rise} blocks, less than 1 block", Severity.Complaint,
                Field: $"{path}.rise"));

        foreach (var entry in material.Entries().Where(entry => !entry.Fallback || material is BandedMaterial))
            CheckRise($"{path}.{entry.Field}", entry.Material, findings);
    }

    private static void CheckBrush(string root, TerrainMaterial? material, List<Finding> findings)
    {
        foreach (var (node, path) in Nodes(material, root))
        {
            if (node?.Sampled() is not { } brush || brush.Period >= TerrainThemeRules.BrushFloor) continue;
            findings.Add(new Finding(TerrainThemeRules.BrushTooFine,
                $"the pattern at `{path}` has a period of {Wording.Count(brush.Period, "block")}, "
                + $"less than {TerrainThemeRules.BrushFloor} blocks", Severity.Complaint,
                Field: $"{path}.{brush.PeriodField}"));
        }
    }

    private static IEnumerable<(TerrainMaterial? Material, string Path)> Nodes(TerrainMaterial? material, string path)
    {
        yield return (material, path);
        if (material is null) yield break;
        foreach (var (child, childPath) in Children(material, path))
            foreach (var node in Nodes(child, childPath))
                yield return node;
    }

    private static IEnumerable<(TerrainMaterial? Material, string Path)> Children(TerrainMaterial material, string path) =>
        material.Entries().Where(entry => !entry.Fallback).Select(entry => (entry.Material, $"{path}.{entry.Field}"));
}
