using System.Text.RegularExpressions;

namespace PgmStudio.Pgm.Authoring;

using PgmStudio.Pgm.Editing;
using Dict = Dictionary<string, object?>;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Intent;

/// <summary>
/// Build slice of the declarative generator (new-map-authoring.md §5/§5b; docs/pgm/filter-region-wiring.md
/// template 1). Projects the build intent into the PGM document. Two independent things it may wire, either
/// or both: the buildable rectangles (the over-void bridges/platforms) unioned into <c>build-area</c>,
/// optional no-build <see cref="MapIntent.Build"/> holes subtracted as
/// <c>buildable = complement(build-area, holes…)</c>, all wrapped in the <c>not-build-area</c> negative
/// with void enforcement — <c>block-place=block-place-void-filter</c>, which is <c>not(void)</c> — so
/// players can't bridge over the void outside the buildable region and terrain-backed columns stay
/// editable. Breaking is the same rule with an exception: <c>block-break=block-break-void-filter</c> also
/// admits what the dressing stage leaves hanging over the void, so a canopy past a coast can still be cut
/// down instead of standing there for the match. The pair is the shape <c>docs/pgm/template.xml</c> writes,
/// down to the two ids, and it is the whole of what a board says about the void: one rule, scoped to the
/// ground outside the buildable region, ordered last. Sets the build height cap regardless.
/// <para>Mirror of <c>RegionCategorizer</c>'s build derivation (<c>DeriveBuildIds</c> walks the
/// negative/complement subtree under a void rule): the areas, the union, the complement and the holes all
/// read back as <c>build</c>; the negative as <c>other</c> + <c>rule_container</c>.</para>
/// <para>Idempotent clear-then-build (the entity-replace save path rebuilds anyway).</para>
/// </summary>
public static class BuildGenerator
{
    private const string VoidMessage = "You may not edit the void!";

    /// <summary>The message a board's own block rule refuses with. With the <c>everywhere</c> region it is
    /// what marks the rule as this generator's, so a re-apply finds it.</summary>
    private const string EditMessage = "You may not edit this map!";

    /// <summary>The filter an <see cref="BuildModes.Only"/> board's rule names. Named, so the writer gives it
    /// an id the rule can reference; its material leaves are synthetic (<see cref="OnlyLeafPrefix"/>), so they
    /// are written inside it.</summary>
    private const string OnlyFilterId = "build-only";
    private const string OnlyLeafPrefix = "__build-only";

    // A region this generator does not write. A stored document carrying one is scrubbed on re-apply, so a
    // board cannot hold a second void rule beside the template's — and an `everywhere` rule beside it is not
    // a second opinion but the deciding one, because PGM stops at the first apply rule that decides.
    private const string ScrubbedVoidAreaId = "void-enforcement-area";

    // The two ids docs/pgm/template.xml uses, and they are the template's for a reason: the pair is what a
    // loading PGM has been seen to accept, and the corpus writes nothing else.
    private const string BreakVoidFilter = "block-break-void-filter";
    private const string PlaceVoidFilter = "block-place-void-filter";

    // One inline <void/> per use, never a shared named one. A `void` filter is trivial and XmlWriter
    // deliberately never gives it an id -- so a single filter referenced by two parents is hoisted
    // into the filters block by the >= 2 rule, written there as a bare <void/> with the id stripped, and
    // both references come out as <filter id="..."/> pointing at nothing. That document is well-formed,
    // round-trips, and is refused by PGM at load. Synthetic ids stay out of the block entirely.
    private const string PlaceVoidLeaf = "__bvf-void-place";
    private const string BreakVoidLeaf = "__bvf-void-break";

    /// <summary>What the dressing stage puts over the void and a player must still be able to cut down: a
    /// tree's own two materials and every plant the flora overlay scatters. A canopy reaching past a coast
    /// lands in columns with nothing at y=0, and a void rule that covers breaking as well as placing seals
    /// it there for the rest of the match — ground a player stands beside and cannot clear.
    ///
    /// <para>Terrain-forming blocks are deliberately absent. The exception is for what decoration left over
    /// the void, not for the void's own ground: a sea stack or a crag is a shape the author built, and
    /// making stone breakable out there would let a team dismantle the board.</para></summary>
    private static readonly (string FilterId, string Material)[] OverVoidMaterials =
    [
        ("__ovb-log", "log"), ("__ovb-log2", "log 2"),
        ("__ovb-leaves", "leaves"), ("__ovb-leaves2", "leaves 2"),
        ("__ovb-grass", "long grass"), ("__ovb-dandelion", "yellow flower"),
        ("__ovb-flower", "red rose"), ("__ovb-double", "double plant"),
        ("__ovb-lily", "water lily"), ("__ovb-vine", "vine"),
    ];

    /// <summary>Upper bound on the authored build-height cap (blocks). Keeps a stored/out-of-range value
    /// from generating a map with an unreasonable ceiling.</summary>
    public const int MaxBuildHeight = 100;

    public static void Apply(Dict doc, MapIntent intent, Standing? standing = null)
    {
        standing ??= Standing.Stated(intent);
        Clear(doc);
        if (standing.Build is not { } b) return;
        if (standing.MaxHeight is { } h) doc["max_build_height"] = Math.Min(h, MaxBuildHeight);

        switch (b.ModeFor(intent))
        {
            case BuildModes.Never:
                ApplyEverywhere(doc, "never");
                break;
            case BuildModes.Only:
                ApplyEverywhere(doc, OnlyFilter(doc, b.Materials));
                break;
            default:
                if (b.Areas.Count > 0) ApplyBuildAreas(doc, b);
                break;
        }
    }

    /// <summary>One rule over the whole map, deciding every block placed or broken by
    /// <paramref name="filter"/>. Using a block — a door, a button, a chest — is left alone.</summary>
    private static void ApplyEverywhere(Dict doc, string filter) =>
        ZoneWriter.Rules(doc, "everywhere", new ZoneRules { BlockPlace = filter, BlockBreak = filter, EditMessage = EditMessage });

    /// <summary>The filter an <see cref="BuildModes.Only"/> board's rule decides by: any of its materials, or
    /// <c>never</c> where it names none.</summary>
    private static string OnlyFilter(Dict doc, IReadOnlyList<string> materials)
    {
        if (materials.Count == 0) return "never";
        var children = new List<object?>();
        foreach (var (material, i) in materials.Select((material, i) => (material, i)))
        {
            var id = $"{OnlyLeafPrefix}-{i + 1}";
            FilterEditor.CreateFilter(doc, new Dict { ["id"] = id, ["type"] = "material", ["material"] = material });
            children.Add(id);
        }
        FilterEditor.CreateFilter(doc, new Dict { ["id"] = OnlyFilterId, ["type"] = "any", ["children"] = children });
        return OnlyFilterId;
    }

    private static void ApplyBuildAreas(Dict doc, BuildIntent b)
    {
        var areaIds = new List<object?>();
        foreach (var (area, at) in b.Areas.Select((area, at) => (area, at)))
        {
            var id = $"build-area-{at + 1}";
            RegionEditor.CreatePolygon(doc, id, area.Corners, "build");
            areaIds.Add(id);
        }

        // ≥2 rects → union them into build-area; a lone rectangle is the area region itself.
        string buildAreaId;
        if (areaIds.Count >= 2)
        {
            RegionEditor.GroupRegions(doc, new Dict { ["type"] = "union", ["id"] = "build-area", ["child_ids"] = areaIds });
            buildAreaId = "build-area";
        }
        else buildAreaId = (string)areaIds[0]!;

        // holes (no-build cutouts) → buildable = complement(build-area, hole…); none → buildable = build-area.
        string buildableId = buildAreaId;
        if (b.Holes.Count > 0)
        {
            var holeIds = CreateRects(doc, b.Holes, "build-hole", "build");
            var children = new List<object?> { buildAreaId };
            children.AddRange(holeIds);
            RegionEditor.GroupRegions(doc, new Dict { ["type"] = "complement", ["id"] = "buildable", ["child_ids"] = children });
            buildableId = "buildable";
        }

        // "everywhere except the buildable region" — the void-enforcement wrapper.
        RegionEditor.GroupRegions(doc, new Dict { ["type"] = "negative", ["id"] = "not-build-area", ["child_ids"] = new List<object?> { buildableId } });

        // void enforcement, one scope at a time: the place side is not(void), which denies placing where the
        // column is void, and the break side is the same rule with what decoration leaves over the void
        // carved out of it. Each side gets its own inline <void/> — see PlaceVoidLeaf.
        FilterEditor.CreateFilter(doc, new Dict { ["id"] = PlaceVoidLeaf, ["type"] = "void" });
        FilterEditor.CreateFilter(doc, new Dict { ["id"] = PlaceVoidFilter, ["type"] = "not", ["child"] = PlaceVoidLeaf });
        EnsureBreakVoidFilter(doc);
        ZoneWriter.Rules(doc, "not-build-area", new ZoneRules
        {
            BlockPlace = PlaceVoidFilter, BlockBreak = BreakVoidFilter, EditMessage = VoidMessage,
        });
    }

    /// <summary>The break-side filter: allow over ground exactly as the place side does, and over the void
    /// allow only what decoration puts there. One <c>any</c> of synthetic leaves so the serializer inlines
    /// it, the same idiom the wool-room whitelist uses — and its own inline <c>void</c> rather than the
    /// place side's, so neither is a shared filter the writer has to hoist and strip the id from.
    /// <para>What it writes is <c>docs/pgm/template.xml</c>'s pair:
    /// <c>any(all(any(material…), void), block-place-void-filter)</c>.</para></summary>
    private static void EnsureBreakVoidFilter(Dict doc)
    {
        if (DocAccess.Filters(doc).ContainsKey(BreakVoidFilter)) return;

        var materials = new List<object?>();
        foreach (var (filterId, material) in OverVoidMaterials)
        {
            FilterEditor.CreateFilter(doc, new Dict { ["id"] = filterId, ["type"] = "material", ["material"] = material });
            materials.Add(filterId);
        }
        FilterEditor.CreateFilter(doc, new Dict { ["id"] = BreakVoidLeaf, ["type"] = "void" });
        FilterEditor.CreateFilter(doc, new Dict { ["id"] = "__ovb-any", ["type"] = "any", ["children"] = materials });
        FilterEditor.CreateFilter(doc, new Dict
        {
            ["id"] = "__ovb-over-void", ["type"] = "all",
            ["children"] = new List<object?> { "__ovb-any", BreakVoidLeaf },
        });
        FilterEditor.CreateFilter(doc, new Dict
        {
            ["id"] = BreakVoidFilter, ["type"] = "any",
            ["children"] = new List<object?> { "__ovb-over-void", PlaceVoidFilter },
        });
    }

    private static List<object?> CreateRects(Dict doc, List<Rectangle> rects, string prefix, string category)
    {
        var ids = new List<object?>();
        var n = 1;
        foreach (var r in rects)
        {
            var id = $"{prefix}-{n++}";
            RegionEditor.CreateRegion(doc, new Dict
            {
                ["type"] = "rectangle", ["id"] = id, ["category"] = category,
                ["coords"] = new Dict { ["min_x"] = r.MinX, ["min_z"] = r.MinZ, ["max_x"] = r.MaxX, ["max_z"] = r.MaxZ },
            });
            ids.Add(id);
        }
        return ids;
    }

    private static void Clear(Dict doc)
    {
        var regions = DocAccess.Regions(doc);
        foreach (var k in regions.Keys.Where(IsGenerated).ToList()) regions.Remove(k);
        DocAccess.Filters(doc).Remove(PlaceVoidFilter);
        DocAccess.Filters(doc).Remove(PlaceVoidLeaf);
        DocAccess.Filters(doc).Remove(BreakVoidFilter);
        DocAccess.Filters(doc).Remove(BreakVoidLeaf);
        DocAccess.Filters(doc).Remove("__ovb-any");
        DocAccess.Filters(doc).Remove("__ovb-over-void");
        // The ids this generator wrote before the pair was named after the template. A stored document
        // still carrying them is cleaned on re-apply rather than left with two filter sets, one of which
        // is the one PGM refuses.
        DocAccess.Filters(doc).Remove("no-void");
        DocAccess.Filters(doc).Remove("is-void");
        DocAccess.Filters(doc).Remove("over-void-breakable");
        foreach (var (filterId, _) in OverVoidMaterials) DocAccess.Filters(doc).Remove(filterId);
        DocAccess.Filters(doc).Remove(OnlyFilterId);
        foreach (var k in DocAccess.Filters(doc).Keys.Where(k => k.StartsWith(OnlyLeafPrefix, StringComparison.Ordinal)).ToList())
            DocAccess.Filters(doc).Remove(k);
        if (doc.GetValueOrDefault("apply_rules") is List<object?> rules)
            rules.RemoveAll(r => r is Dict d
                && (d.GetValueOrDefault("region") as string is "not-build-area" or ScrubbedVoidAreaId
                    || (d.GetValueOrDefault("region") as string == "everywhere" && d.GetValueOrDefault("message") as string == EditMessage)));
    }

    private static bool IsGenerated(string k) =>
        k is "build-area" or "not-build-area" or "buildable" or ScrubbedVoidAreaId
        || Regex.IsMatch(k, @"^build-area-\d+$") || Regex.IsMatch(k, @"^__build-area-\d+-") || Regex.IsMatch(k, @"^build-hole-\d+$")
        || Regex.IsMatch(k, @"^void-enforcement-exclusion-\d+$");
}
