using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

/// <summary>Raises each strip of void between a coast and a build zone (<see cref="ZoneGaps"/>), largest first.</summary>
public static class BuildZoneGap
{
    /// <summary>The most patches reported before the rest are summarised.</summary>
    private const int MostReported = 8;

    /// <summary>The patches of void between a coast and a build zone that nobody may build across, largest first.</summary>
    /// <param name="zones">The grid, its y=0 layer read.</param>
    /// <param name="occupied">Every column a block stands in at any height.</param>
    public static Findings Check(ZoneFront.Grid zones, IReadOnlySet<(int X, int Z)> occupied)
    {
        var patches = ZoneGaps.Of(zones, occupied.Contains);
        var findings = new List<Finding>();
        foreach (var patch in patches.Take(MostReported))
            findings.Add(new Finding(EditZoneRules.BuildZoneGap,
                $"the void between a coast and a build region at x between {patch.MinX} and {patch.MaxX}, "
                + $"z between {patch.MinZ} and {patch.MaxZ} is up to {Wording.Count(patch.Width, "block")} wide across "
                + $"{Wording.Count(patch.Columns, "column", "columns")}, less than {ZoneGaps.Reach} blocks",
                Severity.Complaint, Subjects: [$"{patch.MinX},{patch.MinZ}"]));
        if (patches.Count > MostReported)
            findings.Add(new Finding(EditZoneRules.BuildZoneGap,
                $"the layout has {Wording.Count(patches.Count - MostReported, "further void", "further voids")} "
                + "between a coast and a build region, across "
                + $"{Wording.Count(patches.Skip(MostReported).Sum(patch => patch.Columns), "column", "columns")}, "
                + $"each less than {ZoneGaps.Reach} blocks wide",
                Severity.Complaint));
        return findings;
    }
}
