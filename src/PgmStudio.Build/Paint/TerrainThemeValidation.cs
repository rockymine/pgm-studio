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

    /// <summary>The rise of a sampled pattern in the wall or fill of a palette is less than 1 block.</summary>
    /// <remarks>Either set the <c>rise</c> of the pattern to at least 1 block, or change the <c>kind</c> of the
    /// pattern to <c>solid</c> or <c>checker</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Theme, RuleConcern.Terrain,
        Name = "flat pattern on a face", Group = CriteriaGroups.Ground)]
    public const string FlatFieldOnAFace = "PT4";

    /// <summary>A paint rule's <c>near</c> names a modifier, a map place or a fluid prop that does not exist,
    /// names more than one, or names none.</summary>
    /// <remarks>Either set one of the rule's <c>near.modifier</c>, <c>near.place</c> or <c>near.fluid</c> to an
    /// id the map has, or delete the <c>near</c> from the <c>paint</c> entry.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Theme, RuleConcern.Terrain,
        Name = "paint rule near nothing", Group = CriteriaGroups.Ground)]
    public const string HeldToNothing = "PT7";

    /// <summary>Grass, podzol, mycelium or farmland of the ground lay under a full block of a piece, and the build
    /// turned it to dirt.</summary>
    /// <remarks>Change the <c>surface</c> of the palette under the pieces the finding names in <c>themes</c> to a
    /// material without grass, only where dirt is unwanted.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Theme, RuleConcern.Terrain, RuleConcern.World,
        Name = "grass turned to dirt", Group = CriteriaGroups.Blocks, Verdict = Verdicts.Report)]
    public const string GrassTurnedToDirt = "PT8";

    /// <summary>The finest period a sampled pattern may vary over, in blocks — <see cref="BrushTooFine"/>'s
    /// one number (author).</summary>
    public const int BrushFloor = 2;
}

/// <summary>What a terrain theme's own materials cannot do, whatever ground they are painted on.</summary>
public static class TerrainThemeValidation
{
    /// <summary>Every fault a theme's own materials can name.</summary>
    public static Findings Check(TerrainTheme theme)
    {
        var findings = new List<Finding>();
        findings.AddRange(FieldCheck.Of(ThemeFields.Rows, theme));
        CheckBrush("rim", theme.Rim.Material, findings);
        CheckBrush("surface", theme.Surface.Material, findings);
        CheckBrush("fill", theme.Fill, findings);

        // The wall is asked only where it paints. A theme built from one material binds that material to
        // every bucket and disables the ones it does not want (TerrainTheme.OfMaterial), so a wall nothing
        // writes would answer a second time for the fill's own fault.
        if (theme.WallEnabled)
        {
            CheckBrush("wall", theme.Wall, findings);
            CheckRise("wall", theme.Wall, findings);
        }

        // The fill is asked as the wall is. Ground is cut wherever a board has a cliff, a tunnel or a void
        // edge, and the face that cut leaves is the fill — so a field flat through it stripes exactly where a
        // player is closest to it (author).
        CheckRise("fill", theme.Fill, findings);
        return findings;
    }

    /// <summary>Every sampled field in a bucket read from the side that states no vertical period. A face is
    /// met edge-on, so a field of the plane gives each of its columns one answer and it comes out striped.
    ///
    /// <para>Every field in the tree is asked, a band of a stack included and whatever that band's thickness:
    /// a course sits against the courses around it, so a field flat through one still meets its neighbours in
    /// a straight seam. A rise is never nought on a face (author).</para></summary>
    private static void CheckRise(string bucket, TerrainMaterial? material, List<Finding> findings)
    {
        if (material is null) return;

        if (material.Sampled() is { Rise: <= 0 } field)
            findings.Add(new Finding(TerrainThemeRules.FlatFieldOnAFace,
                $"the pattern at `{bucket}` has a rise of {field.Rise} blocks, less than 1 block", Severity.Complaint,
                Field: $"{bucket}.rise"));

        foreach (var entry in material.Entries().Where(entry => !entry.Fallback || material is BandedMaterial))
            CheckRise($"{bucket}.{entry.Field}", entry.Material, findings);
    }

    /// <summary>Every sampled pattern in a bucket whose period is under
    /// <see cref="TerrainThemeRules.BrushFloor"/>, nested ones included — a field inside a voronoi's band
    /// paints at its own scale and is as fine as it says it is.</summary>
    private static void CheckBrush(string bucket, TerrainMaterial? material, List<Finding> findings)
    {
        foreach (var (node, path) in Nodes(material, bucket))
        {
            if (node?.Sampled() is not { } brush || brush.Period >= TerrainThemeRules.BrushFloor) continue;
            findings.Add(new Finding(TerrainThemeRules.BrushTooFine,
                $"the pattern at `{path}` has a period of {Wording.Count(brush.Period, "block")}, "
                + $"less than {TerrainThemeRules.BrushFloor} blocks", Severity.Complaint,
                Field: $"{path}.{brush.PeriodField}"));
        }
    }

    /// <summary>Every material in a tree with its path, the root included.</summary>
    internal static IEnumerable<(TerrainMaterial? Material, string Path)> Nodes(TerrainMaterial? material, string path)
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
