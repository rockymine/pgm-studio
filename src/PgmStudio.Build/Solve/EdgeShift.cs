using PgmStudio.Fields.Noise;
using PgmStudio.Geom;

namespace PgmStudio.Build.Solve;

/// <summary>Edges of a ground moved a block: downhill where the column at the foot rises onto the one over it.</summary>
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

    private static (Column Foot, int Top) Raised(IReadOnlyDictionary<Column, int> tops, Column head, Side down) => (head.Toward(down), tops[head]);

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
