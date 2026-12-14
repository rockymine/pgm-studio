using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Playability;

/// <summary>
/// Whether the middle build zone fits the front the layout offers between two teams
/// (<see cref="EditZoneRules.CrossingWithoutZone"/>, <see cref="EditZoneRules.ZoneShortOfFront"/>).
///
/// <para><b>The read runs in rows across the line between the teams.</b> The teams part along the axis their
/// things lie apart on; where they lie about diagonally, along the centre line that meets the least ground. Each
/// row is walked out from the centre to the first coast on either side. A ground piece lying wholly inside the
/// zone's reach along the axis is a stepping stone, not a coast, and a row with coast ground at the centre is
/// joined.</para>
///
/// <para><b>The front is every run of facing rows that meets the zone.</b> A row faces when its gap is at most
/// the zone's median gap plus <see cref="FacingSlack"/> or a quarter of it, or when it is joined; a recess ends
/// the run, so a zone docked on one extrusion is held to that extrusion.</para>
///
/// <para><b>Halves joined by ground need no zone.</b> Where one joined run is at least
/// <see cref="JoinedColumns"/> wide and at least half the front, nothing is raised.</para>
///
/// <para><b>The measures are read before they are judged</b> (<see cref="Read"/>): the front and the zone across
/// the axis, the share of the front the zone covers, how its ends stand against the front's and the mid island's
/// (<see cref="EdgeAlignment"/>), and how far one team's half of the front lies shifted from the other's.</para>
/// </summary>
public static class BuildZoneFit
{
    /// <summary>The widest gap, in blocks, across which two coasts still offer a crossing a player expects to
    /// build.</summary>
    public const int CrossingGap = 40;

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

    /// <summary>The narrowest stepping stone, across the axis, whose edges a zone end may align with.</summary>
    public const int IslandAcross = 10;

    /// <summary>The narrowest joined run, in rows, that joins the halves.</summary>
    public const int JoinedColumns = 10;

    /// <summary>The least slack, in blocks, a facing row's gap may exceed the zone's median gap by.</summary>
    public const int FacingSlack = 6;

    /// <summary>How far, in blocks, a half's coast may stand behind or before its coast under the zone and still
    /// belong to its front.</summary>
    public const int HalfSlack = 3;

    /// <summary>How far along the axis, in blocks, a build zone off the centre line still counts as the middle
    /// one.</summary>
    private const int NearCentre = 30;

    /// <summary>
    /// The middle zone measured against the front, in world blocks across the axis. Every span is half-open:
    /// <c>Min</c> the first block, <c>Max</c> one past the last.
    /// </summary>
    /// <param name="Axis">The axis the front runs along, across the line between the teams: <c>x</c> or <c>z</c>.</param>
    /// <param name="Front">The front the facing coasts offer.</param>
    /// <param name="Zone">The middle build zone.</param>
    /// <param name="Share">The share of the front's rows the zone covers.</param>
    /// <param name="Ends">How the zone's ends stand inside the front's: positive inset, negative overhang.</param>
    /// <param name="Island">The widest mid island at least <see cref="IslandAcross"/> wide, where there is one.</param>
    /// <param name="IslandEnds">How the zone's ends stand inside the mid island's.</param>
    /// <param name="LowHalf">The front of the half on the low side of the axis between the teams.</param>
    /// <param name="HighHalf">The front of the half on the high side.</param>
    /// <param name="Halves">How far the high half's front lies shifted up the axis from the low half's; null where
    /// the teams lie diagonally, whose halves stand diagonally apart by design.</param>
    /// <param name="Diagonal">Whether the teams' things lie diagonally apart, neither axis more than a quarter
    /// longer than the other.</param>
    /// <param name="Joined">Whether ground joins the halves across enough of the front that no zone is needed.</param>
    public sealed record Reading(
        string Axis, (int Min, int Max) Front, (int Min, int Max) Zone, double Share, EdgeAlignment Ends,
        (int Min, int Max)? Island, EdgeAlignment? IslandEnds,
        (int Min, int Max)? LowHalf, (int Min, int Max)? HighHalf, EdgeAlignment? Halves, bool Diagonal, bool Joined);

    /// <summary>Where the middle zone fails the front between <paramref name="first"/>'s things and
    /// <paramref name="second"/>'s, as complaints. Empty without a y=0 layer, without things on both sides, or
    /// without a build zone near the centre line.</summary>
    public static Findings Check(Editability.Result zones, IReadOnlyList<(double X, double Z)> first,
                                 IReadOnlyList<(double X, double Z)> second) =>
        Measure(zones, first, second).Findings;

    /// <summary>The middle zone's measures against the front, or null where <see cref="Check"/> has nothing to
    /// read.</summary>
    public static Reading? Read(Editability.Result zones, IReadOnlyList<(double X, double Z)> first,
                                IReadOnlyList<(double X, double Z)> second) =>
        Measure(zones, first, second).Reading;

    private static (Reading? Reading, Findings Findings) Measure(Editability.Result zones,
        IReadOnlyList<(double X, double Z)> first, IReadOnlyList<(double X, double Z)> second)
    {
        if (!zones.HasY0 || first.Count == 0 || second.Count == 0) return (null, Findings.None);
        var frame = Frame.Of(zones, Mean(first), Mean(second));
        return frame is null ? (null, Findings.None) : frame.Read();
    }

    private static (double X, double Z) Mean(IReadOnlyList<(double X, double Z)> points) =>
        (points.Average(point => point.X), points.Average(point => point.Z));

    /// <summary>The grid turned so rows run across the line between the teams: <c>along</c> the axis they part
    /// on, <c>across</c> it.</summary>
    private sealed class Frame
    {
        private readonly Editability.Result zones;
        private readonly bool alongX;
        private readonly int centre;
        private readonly bool diagonal;

        private Frame(Editability.Result zones, bool alongX, int centre, bool diagonal)
        {
            this.zones = zones;
            this.alongX = alongX;
            this.centre = centre;
            this.diagonal = diagonal;
        }

        private int Along => alongX ? zones.Width : zones.Height;
        private int Across => alongX ? zones.Height : zones.Width;

        private int Index(int along, int across) => alongX ? across * zones.Width + along : along * zones.Width + across;
        private bool Ground(int along, int across) => !zones.IsVoid[Index(along, across)];
        private bool Bridge(int along, int across) => zones.Bridgeable(Index(along, across));

        /// <summary>The world coordinate of an across row.</summary>
        private int WorldAcross(int across) => across + (alongX ? zones.MinZ : zones.MinX);
        private int WorldAlong(int along) => along + (alongX ? zones.MinX : zones.MinZ);
        private string AcrossAxis => alongX ? "z" : "x";

        public static Frame? Of(Editability.Result zones, (double X, double Z) first, (double X, double Z) second)
        {
            var (dx, dz) = (Math.Abs(second.X - first.X), Math.Abs(second.Z - first.Z));
            var mid = ((first.X + second.X) / 2, (first.Z + second.Z) / 2);
            int cx = (int)Math.Round(mid.Item1) - zones.MinX, cz = (int)Math.Round(mid.Item2) - zones.MinZ;
            bool alongX;
            var diagonal = Math.Max(dx, dz) <= 1.25 * Math.Min(dx, dz);
            if (!diagonal) alongX = dx >= dz;
            else alongX = GroundNear(zones, cx, true) < GroundNear(zones, cz, false);
            var centre = alongX ? cx : cz;
            if (centre < 0 || centre >= (alongX ? zones.Width : zones.Height)) return null;
            return new Frame(zones, alongX, centre, diagonal);
        }

        /// <summary>The ground on the five lines about a centre line: x lines where <paramref name="onX"/>.</summary>
        private static int GroundNear(Editability.Result zones, int line, bool onX)
        {
            var count = 0;
            for (var offset = -2; offset <= 2; offset++)
            {
                var at = line + offset;
                if (at < 0 || at >= (onX ? zones.Width : zones.Height)) continue;
                for (var other = 0; other < (onX ? zones.Height : zones.Width); other++)
                    if (!zones.IsVoid[onX ? other * zones.Width + at : at * zones.Width + other]) count++;
            }
            return count;
        }

        public (Reading? Reading, Findings Findings) Read()
        {
            var cells = Enumerable.Range(0, Across).SelectMany(across => Enumerable.Range(0, Along).Select(along => (along, across)));

            // The middle zone: the build pieces on the centre line, or the nearest within reach of it.
            var pieces = GridComponents.Label(cells.Where(cell => Bridge(cell.along, cell.across))
                .Select(cell => (X: cell.along, Z: cell.across)));
            int Distance(List<(int X, int Z)> piece) =>
                piece.Any(cell => cell.X == centre) ? 0 : piece.Min(cell => Math.Abs(cell.X - centre));
            if (pieces.Count == 0) return (null, Findings.None);
            var nearest = pieces.Min(Distance);
            if (nearest > NearCentre) return (null, Findings.None);
            var middle = pieces.Where(piece => Distance(piece) <= (nearest == 0 ? 0 : nearest + 5)).SelectMany(piece => piece).ToList();
            int reachLow = middle.Min(cell => cell.X), reachHigh = middle.Max(cell => cell.X);
            int zoneLow = middle.Min(cell => cell.Z), zoneHigh = middle.Max(cell => cell.Z);
            var covered = new bool[Across];
            foreach (var cell in middle) covered[cell.Z] = true;

            // Ground pieces lying wholly inside the zone's reach are stepping stones, not coasts.
            var groundPieces = GridComponents.Label(cells.Where(cell => Ground(cell.along, cell.across))
                .Select(cell => (X: cell.along, Z: cell.across)));
            var stone = new HashSet<(int X, int Z)>();
            var stones = new List<(int Low, int High)>();
            foreach (var piece in groundPieces.Where(piece => piece.Min(cell => cell.X) >= reachLow && piece.Max(cell => cell.X) <= reachHigh))
            {
                foreach (var cell in piece) stone.Add(cell);
                stones.Add((piece.Min(cell => cell.Z), piece.Max(cell => cell.Z)));
            }
            bool Coast(int along, int across) => Ground(along, across) && !stone.Contains((along, across));

            var low = new int[Across];
            var high = new int[Across];
            var joined = new bool[Across];
            for (var across = 0; across < Across; across++)
            {
                low[across] = high[across] = -1;
                if (Coast(centre, across)) { joined[across] = true; continue; }
                for (var along = centre; along >= 0; along--) if (Coast(along, across)) { low[across] = along; break; }
                for (var along = centre; along < Along; along++) if (Coast(along, across)) { high[across] = along; break; }
            }
            bool Faced(int across) => !joined[across] && low[across] >= 0 && high[across] >= 0;
            int Gap(int across) => high[across] - low[across] - 1;

            var zoneRows = Enumerable.Range(zoneLow, zoneHigh - zoneLow + 1).Where(across => covered[across]).ToList();
            var gapsUnder = zoneRows.Where(Faced).Select(Gap).OrderBy(gap => gap).ToList();
            if (gapsUnder.Count == 0 && !zoneRows.Any(across => joined[across])) return (null, Findings.None);
            var median = gapsUnder.Count == 0 ? 0 : gapsUnder[gapsUnder.Count / 2];
            var slack = Math.Max(FacingSlack, median / 4.0);
            var facing = Enumerable.Range(0, Across).Select(across => joined[across] || (Faced(across) && Gap(across) <= median + slack)).ToArray();

            var front = Runs(facing).Where(run => Enumerable.Range(run.Low, run.High - run.Low + 1).Any(across => covered[across])).ToList();
            if (front.Count == 0) return (null, Findings.None);
            int frontLow = front.Min(run => run.Low), frontHigh = front.Max(run => run.High);
            var frontWidth = frontHigh - frontLow + 1;

            var widestJoin = Runs(joined).Where(run => run.High >= frontLow && run.Low <= frontHigh)
                .Select(run => Math.Min(run.High, frontHigh) - Math.Max(run.Low, frontLow) + 1).DefaultIfEmpty(0).Max();
            var halvesJoined = widestJoin >= JoinedColumns && widestJoin * 2 >= frontWidth;

            var island = stones.Where(range => range.High - range.Low + 1 >= IslandAcross)
                .OrderByDescending(range => range.High - range.Low).FirstOrDefault();
            var frontSpan = World(frontLow, frontHigh);
            var zoneSpan = World(zoneLow, zoneHigh);
            (int Min, int Max)? islandSpan = island == default ? null : World(island.Low, island.High);
            var lowHalf = Half(across => low[across] >= 0 ? centre - low[across] : null);
            var highHalf = Half(across => high[across] >= 0 ? high[across] - centre : null);
            var reading = new Reading(AcrossAxis, frontSpan, zoneSpan,
                Enumerable.Range(frontLow, frontWidth).Count(across => covered[across]) / (double)frontWidth,
                EdgeAlignment.Of(frontSpan, zoneSpan),
                islandSpan, islandSpan is { } islandAt ? EdgeAlignment.Of(islandAt, zoneSpan) : null,
                lowHalf, highHalf,
                !diagonal && lowHalf is { } lowAt && highHalf is { } highAt ? EdgeAlignment.Shifted(lowAt, highAt) : null,
                diagonal, halvesJoined);
            if (halvesJoined) return (reading, Findings.None);

            var findings = new List<Finding>();

            // A crossing the front offers: coasts within reach of each other, more than half the void between
            // them neither a build zone nor a stepping stone.
            bool Bridged(int across)
            {
                int from = low[across] + 1, to = high[across] - 1, open = 0;
                for (var along = from; along <= to; along++)
                    if (!Bridge(along, across) && !Ground(along, across)) open++;
                return open * 2 <= to - from + 1;
            }
            var offered = new bool[Across];
            for (var across = frontLow; across <= frontHigh; across++)
                offered[across] = Faced(across) && Gap(across) is > 0 and <= CrossingGap && !Bridged(across);
            foreach (var run in Runs(offered).Where(run => run.High - run.Low + 1 >= CrossingRows))
            {
                var rows = Enumerable.Range(run.Low, run.High - run.Low + 1).ToList();
                var gap = rows.Select(Gap).OrderBy(value => value).ElementAt(rows.Count / 2);
                findings.Add(new Finding(EditZoneRules.CrossingWithoutZone,
                    $"the coasts face each other across {Wording.Count(gap, "block")} at {AcrossAxis} between "
                    + $"{WorldAcross(run.Low)} and {WorldAcross(run.High)}, over {Wording.Count(rows.Count, "row")}, "
                    + "and no build region spans more than half of the void between them",
                    Severity.Complaint, Subjects: [Subject(run.Low)]));
            }

            // A zone that stops short of the front at both ends, aligned with no mid island either.
            int insetLow = zoneLow - frontLow, insetHigh = frontHigh - zoneHigh;
            var allowed = Math.Max(EndSlack, EndShare * frontWidth);
            var onIsland = island != default && Math.Abs(zoneLow - island.Low) <= IslandSlack
                                             && Math.Abs(island.High - zoneHigh) <= IslandSlack;
            if (Math.Min(insetLow, insetHigh) > allowed && !onIsland)
                findings.Add(new Finding(EditZoneRules.ZoneShortOfFront,
                    $"the mid build region spans {AcrossAxis} between {WorldAcross(zoneLow)} and {WorldAcross(zoneHigh)}, "
                    + $"{Wording.Count(insetLow, "block")} and {Wording.Count(insetHigh, "block")} short of the front's ends "
                    + $"at {WorldAcross(frontLow)} and {WorldAcross(frontHigh)}, more than {Wording.Count((int)Math.Floor(allowed), "block")}"
                    + (island != default ? $", and off the mid island's edges at {WorldAcross(island.Low)} and {WorldAcross(island.High)}" : ""),
                    Severity.Complaint, Subjects: [Subject(zoneLow)]));
            return (reading, findings);

            (int Min, int Max) World(int lowRow, int highRow) => (WorldAcross(lowRow), WorldAcross(highRow) + 1);

            // One half's front: the rows where its own coast stands within HalfSlack of where it stands under
            // the zone, the runs of them that meet the zone, from the first such row to the last.
            (int Min, int Max)? Half(Func<int, int?> reach)
            {
                var under = zoneRows.Where(across => !joined[across]).Select(reach).OfType<int>().Order().ToList();
                if (under.Count == 0) return null;
                var halfMedian = under[under.Count / 2];
                var near = Enumerable.Range(0, Across)
                    .Select(across => joined[across] || reach(across) is { } distance && Math.Abs(distance - halfMedian) <= HalfSlack).ToArray();
                var runs = Runs(near).Where(run => Enumerable.Range(run.Low, run.High - run.Low + 1).Any(across => covered[across])).ToList();
                return runs.Count == 0 ? null : World(runs.Min(run => run.Low), runs.Max(run => run.High));
            }

            string Subject(int across)
            {
                var along = WorldAlong(centre);
                var row = WorldAcross(across);
                return alongX ? $"{along},{row}" : $"{row},{along}";
            }
        }

        /// <summary>The runs of true in a row of flags, as inclusive index ranges.</summary>
        private static IEnumerable<(int Low, int High)> Runs(bool[] flags)
        {
            for (var start = 0; start < flags.Length; start++)
            {
                if (!flags[start]) continue;
                var end = start;
                while (end + 1 < flags.Length && flags[end + 1]) end++;
                yield return (start, end);
                start = end;
            }
        }
    }
}
