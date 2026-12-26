using PgmStudio.Geom;

namespace PgmStudio.Measures;

/// <summary>A run of rows where the coasts face each other and no zone spans half the void.</summary>
/// <param name="Rows">The rows, counted across the line between the teams.</param>
/// <param name="Gap">The median void between the coasts.</param>
public readonly record struct OpenCrossing(Span Rows, int Gap);

/// <summary>The middle build zone against the front two coasts offer, in rows across the line between the teams.</summary>
/// <param name="Axis">The axis the front runs along: <c>x</c>, <c>z</c> or <c>slant</c>.</param>
/// <param name="Lines">The steps the rows are counted in.</param>
/// <param name="Front">The rows where the coasts face each other.</param>
/// <param name="Zone">The rows the middle zone spans, empty where there is none.</param>
/// <param name="Pieces">How many build pieces make the middle zone.</param>
/// <param name="Share">How much of the front the zone covers, 0 to 1.</param>
/// <param name="Crossed">The share of facing rows from first crossed to last.</param>
/// <param name="Island">The rows of the widest mid island, or null.</param>
/// <param name="LowHalf">The low side's half of the front.</param>
/// <param name="HighHalf">The high side's half of the front.</param>
/// <param name="Joined">Whether ground joins the halves so no zone is needed.</param>
/// <param name="Crossings">Every run of rows whose coasts face across no zone.</param>
public sealed record ZoneFront(string Axis, Lattice Lines, Span Front, Span Zone, int Pieces, double Share, double Crossed,
    Span? Island, Span? LowHalf, Span? HighHalf, bool Joined, IReadOnlyList<OpenCrossing> Crossings)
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

    /// <summary>How far, in blocks, a zone end may stand off the front's end or a mid island's edge.</summary>
    public const int EndSlack = 3;

    private const int NearCentre = 30;

    private const int NearestSlack = 5;

    private const double DiagonalRatio = 1.25;

    private const string Slant = "slant";

    /// <summary>How the zone's ends stand inside the front's.</summary>
    public Alignment Ends => Alignment.Of(Front, Zone);

    /// <summary>How the zone's ends stand inside the mid island's.</summary>
    public Alignment? IslandEnds => Island is { } island ? Alignment.Of(island, Zone) : null;

    /// <summary>How far the high half's front lies shifted, or null.</summary>
    public Alignment? Halves => LowHalf is { } low && HighHalf is { } high ? Alignment.Shifted(low, high) : null;

    /// <summary>Whether the teams lie diagonally apart.</summary>
    public bool Diagonal => Axis == Slant;

    /// <summary>The world column of a row on the centre line.</summary>
    public Column At(int row) => Lines.ToMap(0, row);

    /// <summary>Whether a coast on this side of its land looks across the front.</summary>
    public bool Faces(Side side) => Diagonal || side.AlongX() == (Axis == "x");

    /// <summary>Where a span of rows lies, in words.</summary>
    /// <param name="span">The rows.</param>
    /// <param name="at">What stands before the axis.</param>
    public string Words(Span span, string at = "")
    {
        if (!Diagonal) return $"{at}{Axis} between {span.Min} and {span.Last}";
        var (first, last) = (At(span.Min), At(span.Last));
        return $"across the line between the teams from {first.X},{first.Z} to {last.X},{last.Z}";
    }

    /// <summary>The front between two teams' places with the middle zone against it, or null where no coasts face each other.</summary>
    /// <param name="land">Every column that is no void.</param>
    /// <param name="zone">Every column of a build zone.</param>
    /// <param name="first">The places of one team.</param>
    /// <param name="second">The places of the other.</param>
    public static ZoneFront? Read(Columns land, Columns zone, IReadOnlyList<(double X, double Z)> first, IReadOnlyList<(double X, double Z)> second)
    {
        if (first.Count == 0 || second.Count == 0 || Lattice.Between(Mean(first), Mean(second), DiagonalRatio) is not { } lines) return null;
        var (ground, zoned) = (lines.Steps(land), lines.Steps(zone));
        if (MiddleOf(zoned) is not { } pieces) return null;
        var middle = Columns.Of(pieces.SelectMany(piece => piece));
        var stones = Stones(ground, middle);
        var rows = Rows(ground.Except(Columns.Of(stones.SelectMany(stone => stone))));
        var covered = middle.Select(step => step.Z).ToHashSet();
        if (FacingRows(rows, covered) is not { } facing) return null;

        var runs = Meeting(facing, covered);
        if (runs.Count == 0) return null;
        var front = runs[0].Around(runs[^1]);
        var crossable = ground.Union(zoned);
        bool Spanned(Row row) => Enumerable.Range(1 - row.Low!.Value, row.Gap).Count(along => !crossable.Contains(along, row.At)) * 2 <= row.Gap;

        var faced = facing.Where(front.Contains).Select(at => rows[at]).ToList();
        var crossed = faced.Where(row => row.Joined || Spanned(row)).Select(row => row.At).ToList();
        var island = stones.Select(stone => stone.Bounds.Z).Where(across => across.Length >= IslandAcross).Cast<Span?>().MaxBy(across => across!.Value.Length);
        var open = Span.Runs(rows.Values.Where(row => front.Contains(row.At) && row.Faced && row.Gap is > 0 and <= CrossingGap && !Spanned(row)).Select(row => row.At));
        var axis = lines.Along == (1, 0) ? "z" : lines.Along == (0, 1) ? "x" : Slant;
        var zoneRows = middle.IsEmpty ? new Span(front.Min, front.Min) : middle.Bounds.Z;
        return new ZoneFront(axis, lines, front, zoneRows, pieces.Count, covered.Count(front.Contains) / (double)front.Length,
            crossed.Count == 0 ? 0 : faced.Count(row => crossed[0] <= row.At && row.At <= crossed[^1]) / (double)faced.Count,
            island, Half(rows.Values, covered, row => row.Low), Half(rows.Values, covered, row => row.High), JoinsHalves(rows.Values, front),
            [.. open.Select(run => new OpenCrossing(run, Median(rows.Values.Where(row => run.Contains(row.At)).Select(row => row.Gap))))]);
    }

    private readonly record struct Row(int At, bool Joined, int? Low, int? High)
    {
        public bool Faced => !Joined && Low is not null && High is not null;

        public int Gap => High!.Value + Low!.Value - 1;
    }

    private static IReadOnlyList<Columns>? MiddleOf(Columns zoned)
    {
        var pieces = zoned.Components().Select(piece => (Piece: piece, Away: piece.Min(step => Math.Abs(step.X)))).ToList();
        var nearest = pieces.Count == 0 ? 0 : pieces.Min(piece => piece.Away);
        return nearest > NearCentre ? null : [.. pieces.Where(piece => piece.Away <= (nearest == 0 ? 0 : nearest + NearestSlack)).Select(piece => piece.Piece)];
    }

    private static List<Columns> Stones(Columns ground, Columns middle)
    {
        var land = ground.Components();
        if (!middle.IsEmpty) return [.. land.Where(piece => piece.Bounds.X.Around(middle.Bounds.X) == middle.Bounds.X)];
        var (before, past) = (ground.Bounds with { MaxX = 0 }, ground.Bounds with { MinX = 1 });
        var (low, high) = (land.MaxBy(piece => piece.Count(before.Contains)), land.MaxBy(piece => piece.Count(past.Contains)));
        return [.. land.Where(piece => piece != low && piece != high)];
    }

    private static IReadOnlyDictionary<int, Row> Rows(Columns coast) =>
        coast.Select(step => step.Z).Distinct().Order().ToDictionary(row => row, row => new Row(row, coast.Contains(0, row), Reach(coast, row, Side.West), Reach(coast, row, Side.East)));

    private static int? Reach(Columns coast, int row, Side side)
    {
        var centre = new Column(0, row);
        return Enumerable.Range(1, Math.Max(0, coast.Bounds.InFrom(side, centre))).Where(steps => coast.Contains(centre.Toward(side, steps))).Select(steps => (int?)steps).FirstOrDefault();
    }

    private static IEnumerable<Row> Offered(IEnumerable<Row> rows)
    {
        var anyJoined = rows.Any(row => row.Joined);
        return rows.Where(row => row.Joined || (row.Faced && (!anyJoined || row.Gap <= CrossingGap)));
    }

    private static List<int>? FacingRows(IReadOnlyDictionary<int, Row> rows, HashSet<int> covered)
    {
        var asked = (covered.Count == 0 ? Offered(rows.Values) : rows.Values.Where(row => covered.Contains(row.At))).ToList();
        if (!asked.Any(row => row.Joined || row.Faced)) return null;
        var median = Median(asked.Where(row => row.Faced).Select(row => row.Gap));
        var most = median + Math.Max(FacingSlack, median / 4.0);
        return [.. rows.Values.Where(row => row.Joined || (row.Faced && row.Gap <= most)).Select(row => row.At)];
    }

    private static List<Span> Meeting(IEnumerable<int> rows, HashSet<int> covered) =>
        [.. Span.Runs(rows).Where(run => covered.Count == 0 || covered.Any(run.Contains))];

    private static Span? Half(IEnumerable<Row> rows, HashSet<int> covered, Func<Row, int?> reach)
    {
        var reaches = rows.Where(row => !row.Joined && covered.Contains(row.At)).Select(reach).OfType<int>().ToList();
        if (reaches.Count == 0) return null;
        var median = Median(reaches);
        var near = Meeting(rows.Where(row => row.Joined || (reach(row) is { } away && Math.Abs(away - median) <= HalfSlack)).Select(row => row.At), covered);
        return near.Count == 0 ? null : near[0].Around(near[^1]);
    }

    private static bool JoinsHalves(IEnumerable<Row> rows, Span front)
    {
        var widest = Span.Runs(rows.Where(row => row.Joined).Select(row => row.At)).Select(run => run.Shared(front)).DefaultIfEmpty(0).Max();
        return widest >= JoinedColumns && widest * 2 >= front.Length;
    }

    private static int Median(IEnumerable<int> values) => values.Order().ToList() is { Count: > 0 } sorted ? sorted[sorted.Count / 2] : 0;

    private static (double X, double Z) Mean(IReadOnlyList<(double X, double Z)> points) =>
        (points.Average(point => point.X), points.Average(point => point.Z));
}
