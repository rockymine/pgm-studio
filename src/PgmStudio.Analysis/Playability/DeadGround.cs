using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

using Dict = Dictionary<string, object?>;

/// <summary>
/// Ground a player can stand on and nobody can edit — the fault the editability pass exists to find, read off
/// the zones and the walk together (<see cref="EditZoneRules.DeadGround"/>).
///
/// <para><b>What is excluded is named geometrically rather than by name.</b> A spawn and a wool room are
/// sealed deliberately, and both are recognised by the thing that makes them protected: some rule restricts
/// <c>enter</c> on the region. A place a player may not walk into is not a place they expected to build in,
/// and asking the document which regions those are beats matching on <c>"spawn"</c> — a map is free to call
/// its rooms anything.</para>
///
/// <para>Findings come one per connected patch rather than one per column, because a thousand findings over
/// one crag is a thousand ways to miss the second crag. Each names its cell count and its box, which is what
/// makes the claim checkable in-game.</para>
/// </summary>
public static class DeadGround
{
    /// <summary>The most patches reported before the rest are summarised. A map with more than this has a
    /// systematic fault rather than a list of spots, and the count says so better than the list would.</summary>
    private const int MostReported = 8;

    /// <summary>Patches of standable ground that no player may edit, largest first.</summary>
    /// <param name="uneditable">Every column without a block at y=0 that no player may edit.</param>
    /// <param name="walk">The ground a player walks.</param>
    /// <param name="data">The map document, for the regions that restrict entry.</param>
    /// <param name="regions">The regions of the document.</param>
    public static Findings Check(Columns uneditable, WalkGround walk, Dict data, IRegionReader regions)
    {
        if (uneditable.IsEmpty) return Findings.None;
        var over = uneditable.Bounds;
        var protectedCells = Protected(data, regions, over);

        var dead = new HashSet<Column>();
        foreach (var cell in walk.Ground.Select(place => place.Cell).Distinct())
        {
            if (uneditable.Contains(cell) && !protectedCells.Contains(cell)) dead.Add(cell);
        }
        if (dead.Count == 0) return Findings.None;

        var patches = Columns.Of(dead).Components(Neighbours.Eight)
            .OrderByDescending(patch => patch.Count)
            .ToList();

        var findings = new List<Finding>();
        foreach (var patch in patches.Take(MostReported))
        {
            var box = patch.Bounds;
            findings.Add(new Finding(EditZoneRules.DeadGround,
                $"the ground at x between {box.MinX} and {box.LastX}, z between {box.MinZ} and {box.LastZ}, "
                + $"{Wording.Count(patch.Count, "column", "columns")}, has no build region over it and no block "
                + "at height 0",
                Severity.Complaint, Subjects: [$"{box.MinX},{box.MinZ}"]));
        }
        if (patches.Count > MostReported)
            findings.Add(new Finding(EditZoneRules.DeadGround,
                $"the layout has {Wording.Count(patches.Count - MostReported, "further patch", "further patches")} "
                + "of ground with no build region over it and no block at height 0, across "
                + $"{Wording.Count(patches.Skip(MostReported).Sum(patch => patch.Count), "column", "columns")}",
                Severity.Complaint));
        return findings;
    }

    private static Columns Protected(Dict data, IRegionReader regions, ColumnRect over) =>
        MapDoc.AsList(data.GetValueOrDefault("apply_rules")).OfType<Dict>()
            .Where(rule => rule.GetValueOrDefault("enter") is string { Length: > 0 })
            .Select(rule => regions.Covered(rule.GetValueOrDefault("region"), over)).OfType<Columns>()
            .Aggregate(Columns.Empty, (all, held) => all.Union(held));
}
