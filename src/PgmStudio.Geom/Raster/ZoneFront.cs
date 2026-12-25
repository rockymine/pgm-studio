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

    /// <summary>The fewest rows of facing coasts that make a crossing.</summary>
    public const int CrossingRows = 5;

    /// <summary>How far, in blocks, a zone end may stand off the front's end or a mid island's edge.</summary>
    public const int EndSlack = 3;

    /// <summary>The share of the front, inside its end, that counts as the end.</summary>
    public const double EndShare = 0.05;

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
    public readonly record struct Crossing(Span Rows, int Gap);

    /// <summary>The middle zone against the front, in world blocks, every span half-open.</summary>
    /// <param name="Axis">The axis the front runs along: <c>x</c>, <c>z</c> or <c>slant</c>.</param>
    /// <param name="Origin">Where the centre line's row 0 stands.</param>
    /// <param name="Step">The world step from one row to the next.</param>
    /// <param name="Front">The rows where the coasts face each other.</param>
    /// <param name="Zone">The rows the middle zone spans, empty where there is none.</param>
    /// <param name="Pieces">How many build pieces make the middle zone.</param>
    /// <param name="Share">How much of the front the zone covers, 0 to 1.</param>
    /// <param name="Crossed">The share of facing rows from first crossed to last.</param>
    /// <param name="Ends">How the zone's ends stand inside the front's.</param>
    /// <param name="Island">The widest mid island, or null.</param>
    /// <param name="IslandEnds">How the zone's ends stand inside the mid island's.</param>
    /// <param name="LowHalf">The low side's half of the front.</param>
    /// <param name="HighHalf">The high side's half of the front.</param>
    /// <param name="Halves">How far the high half's front lies shifted, or null.</param>
    /// <param name="Diagonal">Whether the teams lie diagonally apart.</param>
    /// <param name="Joined">Whether ground joins the halves so no zone is needed.</param>
    /// <param name="Crossings">Every run of rows whose coasts face across no zone.</param>
    public sealed record Reading(
        string Axis, (double X, double Z) Origin, (double X, double Z) Step, Span Front, Span Zone, int Pieces, double Share, double Crossed,
        Alignment Ends, Span? Island, Alignment? IslandEnds,
        Span? LowHalf, Span? HighHalf, Alignment? Halves, bool Diagonal, bool Joined,
        IReadOnlyList<Crossing> Crossings)
    {
        /// <summary>The world column at <paramref name="across"/> on the centre line.</summary>
        public Column At(int across) =>
            ((int)Math.Floor(Origin.X + across * Step.X), (int)Math.Floor(Origin.Z + across * Step.Z));

        /// <summary>Whether a coast on this side of its land looks across the front.</summary>
        public bool Faces(Side side) => Axis == "slant" || side.AlongX() == (Axis == "x");

        /// <summary>Where a span of rows lies, in words.</summary>
        /// <param name="span">The rows, half-open.</param>
        /// <param name="at">What stands before the axis.</param>
        public string Words(Span span, string at = "")
        {
            if (Axis != "slant") return $"{at}{Axis} between {span.Min} and {span.Max - 1}";
            var (first, last) = (At(span.Min), At(span.Max - 1));
            return $"across the line between the teams from {first.X},{first.Z} to {last.X},{last.Z}";
        }
    }

    /// <summary>The front between two teams' places with the middle zone against it, or null where no coasts face each other.</summary>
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
        private readonly (double X, double Z) origin;
        private readonly (double X, double Z) step;

        private Frame(Grid grid, bool alongX, int centre, bool diagonal, (double X, double Z) origin, (double X, double Z) step)
        {
            this.grid = grid;
            this.alongX = alongX;
            this.centre = centre;
            this.diagonal = diagonal;
            this.origin = origin;
            this.step = step;
        }

        private int Along => alongX ? grid.Width : grid.Height;
        private int Across => alongX ? grid.Height : grid.Width;

        private int Index(int along, int across) => alongX ? across * grid.Width + along : along * grid.Width + across;
        private bool Ground(int along, int across) => !grid.Void[Index(along, across)];
        private bool Bridge(int along, int across) => grid.Zone[Index(along, across)];

        private int WorldAcross(int across) => across + (alongX ? grid.MinZ : grid.MinX);

        public static Frame? Of(Grid grid, (double X, double Z) first, (double X, double Z) second)
        {
            var (dx, dz) = (second.X - first.X, second.Z - first.Z);
            var mid = ((first.X + second.X) / 2, (first.Z + second.Z) / 2);
            if (Math.Max(Math.Abs(dx), Math.Abs(dz)) <= 1.25 * Math.Min(Math.Abs(dx), Math.Abs(dz)))
                return Slanted(grid, mid, (dx, dz));
            int cx = (int)Math.Round(mid.Item1) - grid.MinX, cz = (int)Math.Round(mid.Item2) - grid.MinZ;
            var alongX = Math.Abs(dx) >= Math.Abs(dz);
            var centre = alongX ? cx : cz;
            if (centre < 0 || centre >= (alongX ? grid.Width : grid.Height)) return null;
            return new Frame(grid, alongX, centre, false,
                alongX ? (centre + grid.MinX, 0) : (0, centre + grid.MinZ), alongX ? (0, 1) : (1, 0));
        }

        private static Frame? Slanted(Grid grid, (double X, double Z) mid, (double X, double Z) towards)
        {
            var length = Math.Sqrt(towards.X * towards.X + towards.Z * towards.Z);
            if (length == 0 || grid.Width == 0) return null;
            var along = (X: towards.X / length, Z: towards.Z / length);
            var across = (X: -along.Z, Z: along.X);
            double[] cornersX = [grid.MinX, grid.MinX + grid.Width], cornersZ = [grid.MinZ, grid.MinZ + grid.Height];
            var corners = cornersX.SelectMany(x => cornersZ.Select(z => (X: x - mid.X, Z: z - mid.Z))).ToList();
            int alongLow = (int)Math.Floor(corners.Min(corner => corner.X * along.X + corner.Z * along.Z));
            int alongHigh = (int)Math.Ceiling(corners.Max(corner => corner.X * along.X + corner.Z * along.Z));
            int acrossLow = (int)Math.Floor(corners.Min(corner => corner.X * across.X + corner.Z * across.Z));
            int acrossHigh = (int)Math.Ceiling(corners.Max(corner => corner.X * across.X + corner.Z * across.Z));
            int width = alongHigh - alongLow + 1, height = acrossHigh - acrossLow + 1;
            var isVoid = new bool[width * height];
            var zone = new bool[width * height];
            for (var row = 0; row < height; row++)
                for (var column = 0; column < width; column++)
                {
                    double alongAt = alongLow + column, acrossAt = acrossLow + row;
                    var x = (int)Math.Floor(mid.X + alongAt * along.X + acrossAt * across.X) - grid.MinX;
                    var z = (int)Math.Floor(mid.Z + alongAt * along.Z + acrossAt * across.Z) - grid.MinZ;
                    var inside = x >= 0 && x < grid.Width && z >= 0 && z < grid.Height;
                    isVoid[row * width + column] = !inside || grid.Void[z * grid.Width + x];
                    zone[row * width + column] = inside && grid.Zone[z * grid.Width + x];
                }
            return new Frame(new Grid(alongLow, acrossLow, width, height, isVoid, zone), true, -alongLow, true, mid, across);
        }

        public Reading? Read()
        {
            var frame = ColumnRect.FromSize(0, 0, Along, Across);
            var pieces = Columns.Where(frame, cell => Bridge(cell.X, cell.Z)).Components();
            int Distance(Columns piece) =>
                piece.Any(cell => cell.X == centre) ? 0 : piece.Min(cell => Math.Abs(cell.X - centre));
            var nearest = pieces.Count == 0 ? 0 : pieces.Min(Distance);
            if (nearest > NearCentre) return null;
            var middlePieces = pieces.Where(piece => Distance(piece) <= (nearest == 0 ? 0 : nearest + 5)).ToList();
            var middle = middlePieces.SelectMany(piece => piece).ToList();
            var zoned = middle.Count > 0;
            var covered = new bool[Across];
            foreach (var cell in middle) covered[cell.Z] = true;

            var groundPieces = Columns.Where(frame, cell => Ground(cell.X, cell.Z)).Components();
            var stone = new HashSet<Column>();
            var stones = new List<(int Low, int High)>();
            foreach (var piece in zoned ? Between(groundPieces, middle.Min(cell => cell.X), middle.Max(cell => cell.X)) : OffTheSides(groundPieces))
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

            var anyJoined = joined.Any(row => row);
            var zoneRows = Enumerable.Range(0, Across).Where(across => zoned ? covered[across]
                : joined[across] || (Faced(across) && (!anyJoined || Gap(across) <= CrossingGap))).ToList();
            var gapsUnder = zoneRows.Where(Faced).Select(Gap).OrderBy(gap => gap).ToList();
            if (gapsUnder.Count == 0 && !zoneRows.Any(across => joined[across])) return null;
            var median = gapsUnder.Count == 0 ? 0 : gapsUnder[gapsUnder.Count / 2];
            var slack = Math.Max(FacingSlack, median / 4.0);
            var facing = Enumerable.Range(0, Across).Select(across => joined[across] || (Faced(across) && Gap(across) <= median + slack)).ToArray();

            var front = Runs(facing).Where(run => !zoned || Enumerable.Range(run.Low, run.High - run.Low + 1).Any(across => covered[across])).ToList();
            if (front.Count == 0) return null;
            int frontLow = front.Min(run => run.Low), frontHigh = front.Max(run => run.High);
            var frontWidth = frontHigh - frontLow + 1;

            var widestJoin = Runs(joined).Where(run => run.High >= frontLow && run.Low <= frontHigh)
                .Select(run => Math.Min(run.High, frontHigh) - Math.Max(run.Low, frontLow) + 1).DefaultIfEmpty(0).Max();
            var halvesJoined = widestJoin >= JoinedColumns && widestJoin * 2 >= frontWidth;

            var island = stones.Where(range => range.High - range.Low + 1 >= IslandAcross)
                .OrderByDescending(range => range.High - range.Low).FirstOrDefault();
            var frontSpan = World(frontLow, frontHigh);
            var zoneSpan = zoned ? World(middle.Min(cell => cell.Z), middle.Max(cell => cell.Z)) : new Span(frontSpan.Min, frontSpan.Min);
            Span? islandSpan = island == default ? null : World(island.Low, island.High);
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

            var faced = Enumerable.Range(frontLow, frontWidth).Where(across => facing[across]).ToList();
            var crossed = faced.Where(across => joined[across] || Bridged(across)).ToList();

            return new Reading(diagonal ? "slant" : alongX ? "z" : "x", origin, step, frontSpan, zoneSpan, middlePieces.Count,
                Enumerable.Range(frontLow, frontWidth).Count(across => covered[across]) / (double)frontWidth,
                crossed.Count == 0 ? 0 : faced.Count(across => across >= crossed[0] && across <= crossed[^1]) / (double)faced.Count,
                Alignment.Of(frontSpan, zoneSpan),
                islandSpan, islandSpan is { } islandAt ? Alignment.Of(islandAt, zoneSpan) : null,
                lowHalf, highHalf,
                lowHalf is { } lowAt && highHalf is { } highAt ? Alignment.Shifted(lowAt, highAt) : null,
                diagonal, halvesJoined, crossings);

            Span World(int lowRow, int highRow) => new(WorldAcross(lowRow), WorldAcross(highRow) + 1);

            Span? Half(Func<int, int?> reach)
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

        private static IEnumerable<Columns> Between(IReadOnlyList<Columns> land, int low, int high) =>
            land.Where(piece => piece.Min(cell => cell.X) >= low && piece.Max(cell => cell.X) <= high);

        private IEnumerable<Columns> OffTheSides(IReadOnlyList<Columns> land)
        {
            var low = land.MaxBy(piece => piece.Count(cell => cell.X < centre));
            var high = land.MaxBy(piece => piece.Count(cell => cell.X > centre));
            return land.Where(piece => piece != low && piece != high);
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
