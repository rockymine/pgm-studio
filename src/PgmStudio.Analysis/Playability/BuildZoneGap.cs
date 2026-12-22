using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

/// <summary>Raises each strip of void between a coast and a build zone (<see cref="ZoneGaps"/>), largest first.</summary>
public static class BuildZoneGap
{
    /// <summary>The most patches reported before the rest are summarised.</summary>
    private const int MostReported = 8;

    /// <summary>Patches of void between a coast and a build zone that nobody may build across, largest first,
    /// over the zone grid's own y=0 layer. <paramref name="occupied"/> is every column a block stands in at any
    /// height. Empty without a Y=0 layer, where void cannot be told from ground.</summary>
    public static Findings Check(Editability.Result zones, IReadOnlySet<(int X, int Z)> occupied)
    {
        if (!zones.HasY0) return Findings.None;
        var patches = ZoneGaps.Of(BuildZoneFit.GridOf(zones), occupied.Contains);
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
