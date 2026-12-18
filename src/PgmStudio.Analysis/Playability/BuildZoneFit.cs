using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

/// <summary>Whether the middle build zone fits the front the layout offers between two teams, judged on the
/// <see cref="ZoneFront"/> reading (<see cref="EditZoneRules.CrossingWithoutZone"/>,
/// <see cref="EditZoneRules.ZoneShortOfFront"/>).</summary>
public static class BuildZoneFit
{
    /// <summary>The fewest rows of front an offered crossing spans before it is raised.</summary>
    public const int CrossingRows = 5;

    /// <summary>How far, in blocks, a zone end may stand inside the front's end and still close it, at the
    /// least.</summary>
    public const int EndSlack = 3;

    /// <summary>The share of the front a zone end may stand inside the front's end and still close it, where
    /// that is more than <see cref="EndSlack"/>.</summary>
    public const double EndShare = 0.05;

    /// <summary>How far, in blocks, a zone end may stand from a mid island's edge and still align with it.</summary>
    public const int IslandSlack = 3;

    /// <summary>The columns of <paramref name="zones"/> as the front reads them.</summary>
    public static ZoneFront.Grid GridOf(Editability.Result zones) =>
        new(zones.MinX, zones.MinZ, zones.Width, zones.Height, zones.IsVoid, zones.Bridges);

    /// <summary>Where the middle zone fails the front between two teams' things, as complaints.</summary>
    public static Findings Check(Editability.Result zones, IReadOnlyList<(double X, double Z)> first,
                                 IReadOnlyList<(double X, double Z)> second) =>
        Read(zones, first, second) is { } reading ? Judge(reading) : Findings.None;

    /// <summary>The middle zone's measures against the front, or null where <see cref="Check"/> has nothing to
    /// read.</summary>
    public static ZoneFront.Reading? Read(Editability.Result zones, IReadOnlyList<(double X, double Z)> first,
                                          IReadOnlyList<(double X, double Z)> second) =>
        zones.HasY0 ? ZoneFront.Read(GridOf(zones), first, second) : null;

    /// <summary>The allowance a zone end may stand inside the front's end, in blocks.</summary>
    public static double EndAllowance(ZoneFront.Reading reading) =>
        Math.Max(EndSlack, EndShare * (reading.Front.Max - reading.Front.Min));

    /// <summary>Whether both zone ends lie within <see cref="IslandSlack"/> of the mid island's edges.</summary>
    public static bool OnIsland(ZoneFront.Reading reading) =>
        reading.IslandEnds is { } ends && ends.Within(IslandSlack);

    private static Findings Judge(ZoneFront.Reading reading)
    {
        if (reading.Joined) return Findings.None;
        var findings = new List<Finding>();
        foreach (var crossing in reading.Crossings.Where(crossing => crossing.Rows.Max - crossing.Rows.Min >= CrossingRows))
            findings.Add(new Finding(EditZoneRules.CrossingWithoutZone,
                $"the coasts face each other across {Wording.Count(crossing.Gap, "block")} {Where(reading, crossing.Rows, "at ")}, over {Wording.Count(crossing.Rows.Max - crossing.Rows.Min, "row")}, "
                + "and no build region spans more than half of the void between them",
                Severity.Complaint, Subjects: [Subject(reading, crossing.Rows.Min)]));

        var allowed = EndAllowance(reading);
        if (Math.Min(reading.Ends.Low, reading.Ends.High) > allowed && !OnIsland(reading))
            findings.Add(new Finding(EditZoneRules.ZoneShortOfFront,
                $"the mid build region spans {Where(reading, reading.Zone)}, "
                + $"{Wording.Count(reading.Ends.Low, "block")} and {Wording.Count(reading.Ends.High, "block")} short of the front's ends "
                + $"{Ends(reading, reading.Front)}, more than {Wording.Count((int)Math.Floor(allowed), "block")}"
                + (reading.Island is { } island ? $", and off the mid island's edges {Ends(reading, island)}" : ""),
                Severity.Complaint, Subjects: [Subject(reading, reading.Zone.Min)]));
        return findings;
    }

    /// <summary>Where a span of the front's rows lies, in words a player can find in the world.</summary>
    public static string Where(ZoneFront.Reading reading, (int Min, int Max) span, string at = "")
    {
        if (reading.Axis != "slant") return $"{at}{reading.Axis} between {span.Min} and {span.Max - 1}";
        var (first, last) = (reading.At(span.Min), reading.At(span.Max - 1));
        return $"across the line between the teams from {first.X},{first.Z} to {last.X},{last.Z}";
    }

    private static string Ends(ZoneFront.Reading reading, (int Min, int Max) span) =>
        reading.Axis == "slant" ? Where(reading, span) : $"at {span.Min} and {span.Max - 1}";

    private static string Subject(ZoneFront.Reading reading, int across)
    {
        var (x, z) = reading.At(across);
        return $"{x},{z}";
    }
}
