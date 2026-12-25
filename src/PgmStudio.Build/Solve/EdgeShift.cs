using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>Edges moved a block: downhill where the foot rises onto the column over it, uphill where that column is cut.</summary>
public static class EdgeShift
{
    /// <summary>The fewest rows a staircase beside a crease repeats its steps for, for the crease to be jogged.</summary>
    public const int CreaseRows = 3;

    /// <summary>How many times creases are looked for and jogged.</summary>
    public const int CreasePasses = 2;

    /// <summary>The fewest blocks an edge one block high runs straight for, for it to be smeared.</summary>
    public const int SmearedRun = 6;

    /// <summary>About how many blocks a blob of a smeared edge is wide.</summary>
    public const int BlobSize = 4;

    /// <summary>The value from 0 to 1 at or over which a smeared edge moves, so about half of it does.</summary>
    public const double BlobThreshold = 0.5;

    /// <summary>The fewest rows a step runs for along the board's edge for both columns to be cut.</summary>
    public const int LongStep = 4;

    /// <summary>The most rows both columns are cut over.</summary>
    public const int MostRows = 5;

    /// <summary>The shortest piece a long edge is broken into.</summary>
    public const int ShortestPiece = 3;

    /// <summary>The longest piece a long edge is broken into.</summary>
    public const int LongestPiece = 5;

    private const int SaltStride = -99338871;

    /// <summary>Jogs the lower half of every crease beside a wide staircase, which splits it into two offset lines.</summary>
    public static Dictionary<Column, int> OfCreases(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable) =>
        MovedTops.Over(tops, CreasePasses, current => MovedTops.Of(current,
            StaircaseCreases.Of(current).Where(crease => crease.Width >= CreaseRows)
                .SelectMany(crease => crease.Cells.Skip(crease.Cells.Count / 2).Select(head => Raised(current, head, crease.Side))), movable));

    /// <summary>Smears every straight edge one block high downhill in blobs.</summary>
    public static Dictionary<Column, int> OfStraightEdges(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable) =>
        MovedTops.Of(tops,
            from edge in StraightEdges.InOrder(tops, SmearedRun, rise: 1)
            from head in edge.Heads
            let foot = head.Toward(edge.Down)
            where BlobValue(foot.X, foot.Z) >= BlobThreshold
            select Raised(tops, head, edge.Down), movable);

    /// <summary>Moves pieces of every long edge: downhill over a riser one block high, cut back over a taller one.</summary>
    /// <param name="tops">The ground.</param>
    /// <param name="movable">Whether a column may move.</param>
    /// <param name="pass">How many times the edges were broken before.</param>
    public static Dictionary<Column, int> OfLongEdges(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable, int pass) =>
        MovedTops.Of(tops,
            from edge in StraightEdges.InOrder(tops)
            from head in InPieces(edge, pass)
            select tops[head] - tops[head.Toward(edge.Down)] == 1 ? Raised(tops, head, edge.Down) : Cut(tops, head), movable);

    /// <summary>Cuts back every riser across the board's edge: both columns over half a long step, then the inner one.</summary>
    public static Dictionary<Column, int> OfEdgeStrips(IReadOnlyDictionary<Column, int> tops, Func<Column, bool> movable)
    {
        return MovedTops.Of(tops, EdgeStrips.Of(tops).SelectMany(CutColumns).Select(head => Cut(tops, head)), movable);

        static IEnumerable<Column> CutColumns(EdgeStrip strip)
        {
            var both = strip.Rows >= LongStep ? Math.Min(MostRows, strip.Rows / 2) : 0;
            return Enumerable.Range(0, both).SelectMany(row => new[] { strip.Outer(row), strip.Inner(row) }).Append(strip.Inner(both));
        }
    }

    private static (Column Foot, int Top) Raised(IReadOnlyDictionary<Column, int> tops, Column head, Side down) => (head.Toward(down), tops[head]);

    private static (Column Head, int Top) Cut(IReadOnlyDictionary<Column, int> tops, Column head) => (head, tops[head] - 1);

    private static IEnumerable<Column> InPieces(StraightEdge edge, int pass)
    {
        var last = edge.Heads.Count - 1;
        var at = 1 + Hash(1) % 3;
        while (at + ShortestPiece <= last)
        {
            var length = Math.Min(ShortestPiece + Hash(at) % (LongestPiece - ShortestPiece + 1), last - at);
            for (var piece = at; piece < at + length; piece++) yield return edge.Heads[piece];
            at += length + 2 + Hash(at + 7) % 3;
        }

        int Hash(int salt) => (int)(ValueNoise.Bits(edge.Heads[0].X, edge.Heads[0].Z, unchecked((salt + 2 * pass * 1013) * SaltStride)) & 0x7FFF);
    }

    private static double BlobValue(int x, int z)
    {
        var cell = Column.CellHolding(x, z, BlobSize);
        var (east, south) = cell.FirstBlock(BlobSize).OffsetTo((x, z));
        double Corner(int dx, int dz)
        {
            var corner = cell.Shifted(dx, dz);
            return (ValueNoise.Bits(corner.X, corner.Z, 0) & 0xFFFF) / 65535.0;
        }
        double across = Eased((double)east / BlobSize), down = Eased((double)south / BlobSize);
        return (Corner(0, 0) * (1 - across) + Corner(1, 0) * across) * (1 - down)
            + (Corner(0, 1) * (1 - across) + Corner(1, 1) * across) * down;
    }

    private static double Eased(double share) => share * share * (3 - 2 * share);
}
