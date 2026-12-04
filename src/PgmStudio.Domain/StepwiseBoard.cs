using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Domain;

/// <summary>The board a stepwise ground is made on: its symmetry, the part of it that is drawn, the height every
/// step writes in, and the places its steps read. Only the drawn part is stored; every other cell of the board is
/// an image of a drawn cell under the symmetry, and <see cref="Fold"/> says which.</summary>
/// <param name="Name">The board's name.</param>
/// <param name="Symmetry">The board's symmetry as the studio spells it (<c>rot_180</c>, <c>mirror_x</c>, …), or null
/// for a board drawn whole.</param>
/// <param name="CentreX">The x the symmetry turns about, on the studio's lattice, where block x spans
/// [x, x + 1).</param>
/// <param name="CentreZ">The z the symmetry turns about, on the same lattice.</param>
/// <param name="Drawn">The drawn part, in world blocks. Its images under the symmetry do not overlap it.</param>
/// <param name="Bottom">The lowest course a step writes.</param>
/// <param name="Height">The number of courses a step writes, from <paramref name="Bottom"/> up.</param>
/// <param name="Places">The places the steps read, as the places document states them, on the drawn part.</param>
public sealed record StepwiseBoard(
    string Name, string? Symmetry, double CentreX, double CentreZ, BlockRect Drawn, int Bottom, int Height,
    IReadOnlyList<Place> Places)
{
    /// <summary>How many images of the drawn part make the board, the drawn part itself included.</summary>
    public int Images => Geom.Symmetry.Order(Symmetry);

    /// <summary>The <paramref name="image"/>th image of the cell (x, z) (<see cref="Geom.Symmetry.Cell"/>).</summary>
    public (int X, int Z) Image(int x, int z, int image) =>
        Geom.Symmetry.Cell(x, z, Symmetry, CentreX, CentreZ, image);

    /// <summary>The drawn cell that (x, z) is an image of — itself where it is drawn — or null for a cell off the
    /// board.</summary>
    public (int X, int Z)? Fold(int x, int z)
    {
        for (var image = 0; image < Images; image++)
        {
            var (fx, fz) = Image(x, z, image);
            if (fx >= Drawn.MinX && fx < Drawn.MaxX && fz >= Drawn.MinZ && fz < Drawn.MaxZ) return (fx, fz);
        }
        return null;
    }

    /// <summary>The smallest rectangle holding the whole board: the drawn part and every image of it.</summary>
    public BlockRect Whole
    {
        get
        {
            var (minX, minZ, maxX, maxZ) = (int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
            for (var image = 0; image < Images; image++)
            {
                var (ax, az, bx, bz) = Geom.Symmetry.CellRect(Drawn.MinX, Drawn.MinZ, Drawn.MaxX - 1, Drawn.MaxZ - 1,
                                                              Symmetry, CentreX, CentreZ, image);
                (minX, minZ, maxX, maxZ) = (Math.Min(minX, ax), Math.Min(minZ, az), Math.Max(maxX, bx), Math.Max(maxZ, bz));
            }
            return new BlockRect(minX, minZ, maxX + 1, maxZ + 1);
        }
    }

    /// <summary>Every cell of the board, x outermost: the drawn part and its images.</summary>
    public IEnumerable<(int X, int Z)> Cells()
    {
        var whole = Whole;
        for (var x = whole.MinX; x < whole.MaxX; x++)
            for (var z = whole.MinZ; z < whole.MaxZ; z++)
                if (Fold(x, z) is not null) yield return (x, z);
    }

    /// <summary>The place named <paramref name="id"/>, or null where the board has none.</summary>
    public Place? PlaceOf(string id) => Places.FirstOrDefault(place => place.Id == id);
}
