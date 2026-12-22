using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Painting;

/// <summary>The terrain-paint rule ids <see cref="TerrainThemeValidation"/> cites — stable names for what a
/// finding about a theme is about, the way <c>HS*</c> names a house-style fault.</summary>
public static class TerrainThemeRules
{
    /// <summary>A surfacing block in a palette part is more than 1 block thick, or lies below the first band of its
    /// band stack.</summary>
    /// <remarks>Either change the pattern to a <c>banded</c> one whose first band is the surfacing block at a
    /// <c>thickness</c> of 1, or delete the surfacing block from the <c>bands</c>, <c>palette</c> or <c>stops</c>
    /// of the pattern.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Theme, RuleConcern.Terrain)]
    public const string SurfaceBlockBuried = "PT1";

    /// <summary>A band, stop or side of a pattern has no material.</summary>
    /// <remarks>Add a <c>material</c> to the <c>bands</c> entry or the <c>stack</c> entry the finding names. Set
    /// the <c>stops</c> entry the finding names to a block or a pattern.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Theme, RuleConcern.Terrain, Stops = RuleStop.Read)]
    public const string MaterialMissing = "PT2";

    /// <summary>A sampled pattern's period is less than 2 blocks.</summary>
    /// <remarks>Set the <c>cellSize</c> of a <c>cell</c> or <c>voronoi</c> pattern to at least 2 blocks. Set the
    /// <c>scale</c> of a <c>noise</c>, <c>turbulence</c> or <c>electric</c> pattern to at least 2 blocks.</remarks>
    [Rule(RuleCategory.Unsatisfiable, RuleConcern.Theme, RuleConcern.Terrain)]
    public const string BrushTooFine = "PT3";

    /// <summary>The rise of a sampled pattern in the wall or fill of a palette is less than 1 block.</summary>
    /// <remarks>Either set the <c>rise</c> of the pattern to at least 1 block, or change the <c>kind</c> of the
    /// pattern to <c>solid</c> or <c>checker</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Theme, RuleConcern.Terrain)]
    public const string FlatFieldOnAFace = "PT4";

    /// <summary>An island painted with a team colour pattern has the spawns of more than 1 team.</summary>
    /// <remarks>Either split the island with a subtract in <c>shapes</c>, or change the <c>theme</c> of the shape
    /// that paints it to a palette with no team colour pattern.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Theme, RuleConcern.Terrain)]
    public const string TintOverSharedGround = "PT5";

    /// <summary>Snow rests on a block of a tree, or a column of snow is more than 2 blocks high.</summary>
    /// <remarks>Either change the <c>surface.material</c> of the palette that lays the snow to a block that is not
    /// snow, or move the tree the finding names in <c>dressing.props</c>.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Theme, RuleConcern.Terrain)]
    public const string SnowOffGround = "PT6";

    /// <summary>The most whole blocks a column of snow stands, <see cref="SnowOffGround"/>'s number (author).</summary>
    public const int SnowColumnMost = 2;

    /// <summary>A paint rule's <c>near</c> names a modifier or one of the map's places that does not exist, names
    /// both, or names neither.</summary>
    /// <remarks>Either change the <c>near.modifier</c> or the <c>near.place</c> of the paint rule to an id the map
    /// has, or delete the <c>near</c> from the <c>paint</c> entry.</remarks>
    [Rule(RuleCategory.Unknown, RuleConcern.Theme, RuleConcern.Terrain)]
    public const string HeldToNothing = "PT7";

    /// <summary>The finest period a sampled pattern may vary over, in blocks — <see cref="BrushTooFine"/>'s
    /// one number (author).</summary>
    public const int BrushFloor = 2;
}

/// <summary>
/// What a terrain theme's own materials cannot do, whatever ground they are painted on.
///
/// <para>The one rule here is about <b>depth</b>, which is where a theme's materials and its buckets meet: a
/// bucket carries a depth and a material carries no notion of one, so a material that is a <em>pick</em> —
/// a cell, a voronoi, a noise field — writes whichever block it picked into every course the bucket claims.
/// That is the whole of the fault: a block whose meaning is "this is the surface" repeated three courses down
/// is a ground made of its own skin, and it is the single most repeated authoring mistake in this repository
/// (author).</para>
///
/// <para>A <see cref="BandedMaterial"/> is the exception and the answer both: it is a stack rather than a
/// pick, so a surfacing block is legal as its <b>top band at one course</b>, which is what the standard
/// grass-over-two-dirt surface already is.</para>
/// </summary>
public static class TerrainThemeValidation
{
    /// <summary>Every fault a theme's own materials can name. Buckets that carry a depth are the ones asked:
    /// the rim and the surface state their own, and the fill claims everything under them.</summary>
    public static Findings Check(TerrainTheme theme)
    {
        var findings = new List<Finding>();
        CheckCarried("rim", theme.Rim.Material, findings);
        CheckCarried("surface", theme.Surface.Material, findings);
        CheckCarried("fill", theme.Fill, findings);
        CheckDepth("rim", theme.Rim.Material, theme.Rim.Depth, findings);
        CheckDepth("surface", theme.Surface.Material, theme.Surface.Depth, findings);
        CheckDepth("fill", theme.Fill, int.MaxValue, findings);
        CheckBrush("rim", theme.Rim.Material, findings);
        CheckBrush("surface", theme.Surface.Material, findings);
        CheckBrush("fill", theme.Fill, findings);

        // The wall is asked only where it paints. A theme built from one material binds that material to
        // every bucket and disables the ones it does not want (TerrainTheme.OfMaterial), so a wall nothing
        // writes would answer a second time for the fill's own fault.
        if (theme.WallEnabled)
        {
            CheckCarried("wall", theme.Wall, findings);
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

    /// <summary>Every material in a tree with the path it sits at, the root included. The walk both the
    /// empty-member read and the brush read run over, so a pattern reachable by one is reachable by
    /// both.</summary>
    private static IEnumerable<(TerrainMaterial? Material, string Path)> Nodes(TerrainMaterial? material, string path)
    {
        yield return (material, path);
        if (material is null) yield break;
        foreach (var (child, childPath) in Children(material, path))
            foreach (var node in Nodes(child, childPath))
                yield return node;
    }

    /// <summary>Every member of a bucket's material that binds with nothing in it. A pattern's bands, stops
    /// and sides are each a place a material goes, and a document naming the member without the material
    /// binds it to an empty one rather than failing — so the fault has to be looked for rather than
    /// caught.</summary>
    private static void CheckCarried(string bucket, TerrainMaterial? material, List<Finding> findings)
    {
        foreach (var where in Uncarried(material, bucket))
            findings.Add(new Finding(TerrainThemeRules.MaterialMissing,
                $"the entry at `{where}` has no material",
                Field: where));
    }

    /// <summary>The path to every member a pattern states and left empty, the material tree walked to its
    /// leaves. The three pair-carrying members — a stack's band, a voronoi's band, a wall run's stripe — are
    /// each a value type, so an entry naming only its width or its depth carries an empty material rather
    /// than refusing to bind at all.</summary>
    private static IEnumerable<string> Uncarried(TerrainMaterial? material, string path)
    {
        if (material is null) { yield return path; yield break; }

        foreach (var (member, memberPath) in Children(material, path))
            foreach (var gap in Uncarried(member, memberPath))
                yield return gap;
    }

    private static IEnumerable<(TerrainMaterial? Material, string Path)> Children(TerrainMaterial material, string path) =>
        material.Entries().Where(entry => !entry.Fallback).Select(entry => (entry.Material, $"{path}.{entry.Field}"));

    /// <summary>Whether <paramref name="material"/> may fill <paramref name="depth"/> courses. A stack is read
    /// band by band, since a stack is what a depth is <em>for</em>; anything else is a pick, and a pick over
    /// more than one course writes one block into all of them.</summary>
    private static void CheckDepth(string bucket, TerrainMaterial material, int depth, List<Finding> findings)
    {
        // Only the depth axis measures courses. A stack read inward, by world height or by inclination states
        // its thicknesses in rings, in world Y or in degrees, so each of its bands covers the bucket's whole
        // depth and is asked the same question the bucket was.
        if (material is BandedMaterial { Axis: not BandAxis.Depth } across)
        {
            foreach (var band in across.Stack?.Bands ?? []) CheckDepth(bucket, band.Material, depth, findings);
            if (across.Beyond is { } beyond) CheckDepth(bucket, beyond, depth, findings);
            return;
        }

        if (material is BandedMaterial banded)
        {
            var course = 0;
            foreach (var band in banded.Stack?.Bands ?? [])
            {
                // The top band at one course is the surface itself, which is the whole point of the stack.
                var surfacing = Surfacing(band.Material).ToList();
                if (surfacing.Count > 0 && (course > 0 || band.Thickness > 1))
                    findings.Add(Buried(bucket, surfacing[0],
                        course > 0
                            ? $"stands {Wording.Count(course, "course")} below the top of the {bucket}"
                            : $"is {band.Thickness} courses thick at the top of the {bucket}"));
                course += Math.Max(1, band.Thickness);
            }
            return;
        }

        if (depth <= 1) return;
        foreach (var block in Surfacing(material))
        {
            findings.Add(Buried(bucket, block,
                $"fills {(depth == int.MaxValue ? "every one" : $"all {depth}")} of the {bucket}'s courses"));
            break;
        }
    }

    private static Finding Buried(string bucket, (int Id, int Data) block, string how) =>
        new(TerrainThemeRules.SurfaceBlockBuried,
            $"surfacing block {Blocks.Name(block.Id, block.Data)} {how}", Severity.Complaint,
            Field: bucket);

    /// <summary>Every surfacing block a material can resolve to, patterns walked to their leaves by
    /// <see cref="Materials.BlocksOf"/>.</summary>
    private static IEnumerable<(int Id, int Data)> Surfacing(TerrainMaterial material) =>
        Materials.BlocksOf(material).Where(block => Blocks.Is(block.Id, block.Data, BlockTag.Surfacing));
}
