namespace PgmStudio.Fields.Cells;

/// <summary>How far each place lies from the seam between two <see cref="Voronoi"/> cells: 0 on the seam, growing inward.</summary>
/// <param name="Seed">What the cells are drawn from.</param>
/// <param name="CellSize">Its width in blocks.</param>
/// <param name="Rise">Its height, or 0 for one at every height.</param>
public readonly record struct VoronoiField(uint Seed, int CellSize, int Rise = 0)
{
    /// <summary>The distance to the second nearest site less the distance to the nearest.</summary>
    public double At(int x, int y, int z)
    {
        if (Rise <= 0)
        {
            var (flatNear, flatFar, _, _) = Voronoi.NearestTwo(x, z, Seed, CellSize);
            return flatFar - flatNear;
        }
        var (near, far, _, _, _) = Voronoi.NearestTwo(x, y, z, Seed, CellSize, Rise);
        return far - near;
    }
}
