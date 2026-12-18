namespace PgmStudio.Geom.Algorithms;

/// <summary>The middle build zone read against the front two teams' coasts offer, row by row across the line between the teams.</summary>
public static class ZoneFront
{
    /// <summary>The widest gap, in blocks, across which two coasts still offer a crossing.</summary>
    public const int CrossingGap = 40;

    /// <summary>The narrowest stepping stone, across the axis, whose edges a zone end may align with.</summary>
    public const int IslandAcross = 10;

    /// <summary>The narrowest joined run, in rows, that joins the halves.</summary>
    public const int JoinedColumns = 10;

    /// <summary>The least slack, in blocks, a facing row's gap may exceed the zone's median gap by.</summary>
    public const int FacingSlack = 6;

    /// <summary>How far, in blocks, a half's coast may stray from its coast under the zone and stay its front.</summary>
    public const int HalfSlack = 3;

    private const int NearCentre = 30;

    /// <summary>The columns a front is read over, row by row from <c>MinZ</c>, x first.</summary>
    /// <param name="MinX">The first column's x.</param>
    /// <param name="MinZ">The first row's z.</param>
    /// <param name="Width">The columns in a row.</param>
    /// <param name="Height">The rows.</param>
    /// <param name="Void">Whether each column is void.</param>
    /// <param name="Zone">Whether each column lies in a build zone.</param>
    public sealed record Grid(int MinX, int MinZ, int Width, int Height, bool[] Void, bool[] Zone);

    /// <summary>A run of rows where the coasts face each other and no zone spans half the void.</summary>
    /// <param name="Rows">The rows, half-open in world blocks across the axis.</param>
    /// <param name="Gap">The median void between the coasts.</param>
    public readonly record struct Crossing((int Min, int Max) Rows, int Gap);

    /// <summary>The middle zone against the front, in world blocks, every span half-open.</summary>
    /// <param name="Axis">The axis the front runs along: <c>x</c> or <c>z</c>.</param>
    /// <param name="Centre">The line on the other axis the rows are read from.</param>
    /// <param name="Front">The rows where the coasts face each other.</param>
    /// <param name="Zone">The rows the middle zone spans.</param>
    /// <param name="Pieces">How many build pieces make the middle zone.</param>
    /// <param name="Share">How much of the front the zone covers, 0 to 1.</param>
    /// <param name="Ends">How the zone's ends stand inside the front's.</param>
    /// <param name="Island">The widest mid island, or null.</param>
    /// <param name="IslandEnds">How the zone's ends stand inside the mid island's.</param>
    /// <param name="LowHalf">The low side's half of the front.</param>
    /// <param name="HighHalf">The high side's half of the front.</param>
    /// <param name="Halves">How far the high half's front lies shifted, null on diagonals.</param>
    /// <param name="Diagonal">Whether the teams lie diagonally apart.</param>
    /// <param name="Joined">Whether ground joins the halves so no zone is needed.</param>
    /// <param name="Crossings">Every run of rows whose coasts face across no zone.</param>
    public sealed record Reading(
        string Axis, int Centre, (int Min, int Max) Front, (int Min, int Max) Zone, int Pieces, double Share,
        EdgeAlignment Ends, (int Min, int Max)? Island, EdgeAlignment? IslandEnds,
        (int Min, int Max)? LowHalf, (int Min, int Max)? HighHalf, EdgeAlignment? Halves, bool Diagonal, bool Joined,
        IReadOnlyList<Crossing> Crossings)
    {
        /// <summary>The world column at <paramref name="across"/> on the centre line.</summary>
        public (int X, int Z) At(int across) => Axis == "z" ? (Centre, across) : (across, Centre);
    }

    /// <summary>The middle zone against the front between two teams' things, or null.</summary>
    public static Reading? Read(Grid grid, IReadOnlyList<(double X, double Z)> first, IReadOnlyList<(double X, double Z)> second)
    {
        if (first.Count == 0 || second.Count == 0) return null;
        return Frame.Of(grid, Mean(first), Mean(second))?.Read();
    }

    private static (double X, double Z) Mean(IReadOnlyList<(double X, double Z)> points) =>
        (points.Average(point => point.X), points.Average(point => point.Z));

    private sealed class Frame
    {
        private readonly Grid grid;
        private readonly bool alongX;
        private readonly int centre;
        private readonly bool diagonal;

        private Frame(Grid grid, bool alongX, int centre, bool diagonal)
        {
            this.grid = grid;
            this.alongX = alongX;
            this.centre = centre;
            this.diagonal = diagonal;
        }

        private int Along => alongX ? grid.Width : grid.Height;
        private int Across => alongX ? grid.Height : grid.Width;

        private int Index(int along, int across) => alongX ? across * grid.Width + along : along * grid.Width + across;
        private bool Ground(int along, int across) => !grid.Void[Index(along, across)];
        private bool Bridge(int along, int across) => grid.Zone[Index(along, across)];

        private int WorldAcross(int across) => across + (alongX ? grid.MinZ : grid.MinX);
        private int WorldAlong(int along) => along + (alongX ? grid.MinX : grid.MinZ);

        public static Frame? Of(Grid grid, (double X, double Z) first, (double X, double Z) second)
        {
            var (dx, dz) = (Math.Abs(second.X - first.X), Math.Abs(second.Z - first.Z));
            var mid = ((first.X + second.X) / 2, (first.Z + second.Z) / 2);
            int cx = (int)Math.Round(mid.Item1) - grid.MinX, cz = (int)Math.Round(mid.Item2) - grid.MinZ;
            bool alongX;
            var diagonal = Math.Max(dx, dz) <= 1.25 * Math.Min(dx, dz);
            if (!diagonal) alongX = dx >= dz;
            else alongX = GroundNear(grid, cx, true) < GroundNear(grid, cz, false);
            var centre = alongX ? cx : cz;
            if (centre < 0 || centre >= (alongX ? grid.Width : grid.Height)) return null;
            return new Frame(grid, alongX, centre, diagonal);
        }

        private static int GroundNear(Grid grid, int line, bool onX)
        {
            var count = 0;
            for (var offset = -2; offset <= 2; offset++)
            {
                var at = line + offset;
                if (at < 0 || at >= (onX ? grid.Width : grid.Height)) continue;
                for (var other = 0; other < (onX ? grid.Height : grid.Width); other++)
                    if (!grid.Void[onX ? other * grid.Width + at : at * grid.Width + other]) count++;
            }
            return count;
        }

        public Reading? Read()
        {
            var cells = Enumerable.Range(0, Across).SelectMany(across => Enumerable.Range(0, Along).Select(along => (along, across)));

            var pieces = GridComponents.Label(cells.Where(cell => Bridge(cell.along, cell.across))
                .Select(cell => (X: cell.along, Z: cell.across)));
            int Distance(List<(int X, int Z)> piece) =>
                piece.Any(cell => cell.X == centre) ? 0 : piece.Min(cell => Math.Abs(cell.X - centre));
            if (pieces.Count == 0) return null;
            var nearest = pieces.Min(Distance);
            if (nearest > NearCentre) return null;
            var middlePieces = pieces.Where(piece => Distance(piece) <= (nearest == 0 ? 0 : nearest + 5)).ToList();
            var middle = middlePieces.SelectMany(piece => piece).ToList();
            int reachLow = middle.Min(cell => cell.X), reachHigh = middle.Max(cell => cell.X);
            int zoneLow = middle.Min(cell => cell.Z), zoneHigh = middle.Max(cell => cell.Z);
            var covered = new bool[Across];
            foreach (var cell in middle) covered[cell.Z] = true;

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
            if (gapsUnder.Count == 0 && !zoneRows.Any(across => joined[across])) return null;
            var median = gapsUnder.Count == 0 ? 0 : gapsUnder[gapsUnder.Count / 2];
            var slack = Math.Max(FacingSlack, median / 4.0);
            var facing = Enumerable.Range(0, Across).Select(across => joined[across] || (Faced(across) && Gap(across) <= median + slack)).ToArray();

            var front = Runs(facing).Where(run => Enumerable.Range(run.Low, run.High - run.Low + 1).Any(across => covered[across])).ToList();
            if (front.Count == 0) return null;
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
            var crossings = Runs(offered).Select(run =>
            {
                var gaps = Enumerable.Range(run.Low, run.High - run.Low + 1).Select(Gap).Order().ToList();
                return new Crossing(World(run.Low, run.High), gaps[gaps.Count / 2]);
            }).ToList();

            return new Reading(alongX ? "z" : "x", WorldAlong(centre), frontSpan, zoneSpan, middlePieces.Count,
                Enumerable.Range(frontLow, frontWidth).Count(across => covered[across]) / (double)frontWidth,
                EdgeAlignment.Of(frontSpan, zoneSpan),
                islandSpan, islandSpan is { } islandAt ? EdgeAlignment.Of(islandAt, zoneSpan) : null,
                lowHalf, highHalf,
                !diagonal && lowHalf is { } lowAt && highHalf is { } highAt ? EdgeAlignment.Shifted(lowAt, highAt) : null,
                diagonal, halvesJoined, crossings);

            (int Min, int Max) World(int lowRow, int highRow) => (WorldAcross(lowRow), WorldAcross(highRow) + 1);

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
        }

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
