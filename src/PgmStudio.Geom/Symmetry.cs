namespace PgmStudio.Geom;

/// <summary>
/// The one canonical 2-D symmetry transform — reflect/rotate a point or an axis-aligned rectangle about a
/// centre, plus the mode→orbit helpers the authoring phases use. Lives in the dependency-free
/// <c>PgmStudio.Geom</c> leaf so the <b>same</b> formulas serve the WASM client (orbit previews +
/// island/point-aware assignment), the server generator, and the analysis symmetry detector — no
/// per-runtime C# copies. The JS <c>geometry/symmetry.js</c> mirrors these exactly (the live-canvas twin).
/// </summary>
public static class Symmetry
{
    /// <summary>Orbit order: <c>rot_90</c> ⇒ 4, <c>none</c>/empty/unset ⇒ 1 (a single un-fanned unit — the
    /// freeform authoring mode), any other known mode ⇒ 2.</summary>
    public static int Order(string? mode) => string.IsNullOrEmpty(mode) || mode == "none" ? 1 : mode == "rot_90" ? 4 : 2;

    /// <summary>The reflection normal (nx,nz) for a mirror mode, or <c>null</c> for non-mirror modes
    /// (rotations / unknown). The single source for the mirror axes: mirror_x=(1,0), mirror_z=(0,1),
    /// mirror_d1=(1,-1), mirror_d2=(1,1).</summary>
    public static (double Nx, double Nz)? Normal(string? mode) => mode switch
    {
        "mirror_x"  => (1.0, 0.0),
        "mirror_z"  => (0.0, 1.0),
        "mirror_d1" => (1.0, -1.0),
        "mirror_d2" => (1.0, 1.0),
        _ => null,
    };

    /// <summary>Whether the <paramref name="k"/>-th orbit image under <paramref name="mode"/> is a reflection of
    /// the authored unit rather than a rotation of it. A reflection swaps left and right, so anything laid out
    /// from one hand has to be laid out from the other hand on this image to land on its mirror; a rotation
    /// keeps both hands. Image 0 is the unit itself and never reflected.</summary>
    public static bool Reflects(string? mode, int k) => k % 2 != 0 && Normal(mode) is not null;

    /// <summary>The concrete axes that make up a mode's orbit (the C# twin of JS <c>orbitAxes</c>), one per
    /// image beyond the base (length = <see cref="Order"/> − 1): <c>rot_90</c> fans out to
    /// rot_90/rot_180/rot_270; <c>none</c>/empty is order 1 so its orbit is empty (no fanning); every other
    /// mode is its own single axis.</summary>
    public static string[] OrbitAxes(string mode) => mode == "rot_90"
        ? ["rot_90", "rot_180", "rot_270"]
        : string.IsNullOrEmpty(mode) || mode == "none" ? [] : [mode];

    /// <summary>The axis that undoes a given one. Every mirror and the half-turn are their own inverse, so
    /// the two quarter-turns are the only pair this distinguishes — and the distinction is load-bearing
    /// wherever an image cell is used to look a value up in the source it came from: reading a
    /// <c>rot_90</c> image back through <c>rot_90</c> lands on a fourth position rather than on the cell the
    /// image was made from.</summary>
    public static string Inverse(string axis) => axis switch
    {
        "rot_90" => "rot_270",
        "rot_270" => "rot_90",
        _ => axis,
    };

    /// <summary>Reflect a point across the plane through (ox,oz) with horizontal normal (nx,nz).</summary>
    public static (double X, double Z) ReflectPoint(double px, double pz, double nx, double nz, double ox, double oz)
    {
        var n2 = nx * nx + nz * nz;
        if (n2 == 0) return (px, pz);
        var d = 2.0 * ((px - ox) * nx + (pz - oz) * nz) / n2;
        return (px - nx * d, pz - nz * d);
    }

    /// <summary>Rotate a point CCW about (ox,oz); exact for 90° multiples.</summary>
    public static (double X, double Z) RotatePoint(double px, double pz, int degrees, double ox, double oz)
    {
        double dx = px - ox, dz = pz - oz;
        (double rx, double rz) = (((degrees % 360) + 360) % 360) switch
        {
            90 => (-dz, dx),
            180 => (-dx, -dz),
            270 => (dz, -dx),
            _ => (dx, dz),
        };
        return (ox + rx, oz + rz);
    }

    /// <summary>Transform a point by a single <b>concrete axis</b> about (cx,cz): the four mirrors and the
    /// three rotations (incl. <c>rot_270</c>, the third image of a <c>rot_90</c> orbit). This is the C#
    /// twin of JS <c>applySymmetry</c>; unknown axis ⇒ identity.</summary>
    public static (double X, double Z) Apply(double x, double z, string axis, double cx, double cz) => axis switch
    {
        "rot_90"  => RotatePoint(x, z, 90, cx, cz),
        "rot_180" => RotatePoint(x, z, 180, cx, cz),
        "rot_270" => RotatePoint(x, z, 270, cx, cz),
        _ => Normal(axis) is { } n ? ReflectPoint(x, z, n.Nx, n.Nz, cx, cz) : (x, z),
    };

    /// <summary>The <c>k</c>-th orbit image of a point under a named symmetry mode about (cx,cz). Image 0, and
    /// every multiple of the mode's order, is the point itself.</summary>
    public static (double X, double Z) Point(double x, double z, string? mode, double cx, double cz, int k) =>
        k % Order(mode) == 0 ? (x, z) : mode switch
    {
        "rot_90" => RotatePoint(x, z, 90 * k, cx, cz),
        "rot_180" => RotatePoint(x, z, 180, cx, cz),
        _ => Normal(mode) is { } n ? ReflectPoint(x, z, n.Nx, n.Nz, cx, cz) : (x, z),
    };

    /// <summary>The member of a point's orbit that stands for all of it: of the point and its images, the one
    /// with the least z and, of those, the least x, to a millionth of a block. Every image of a point answers
    /// the same one, so a value read there reads alike at every image.</summary>
    public static (double X, double Z) Canonical(double x, double z, string? mode, double cx, double cz)
    {
        (double X, double Z) best = (Math.Round(x, 6), Math.Round(z, 6));
        for (var k = 1; k < Order(mode); k++)
        {
            var (imageX, imageZ) = Point(x, z, mode, cx, cz, k);
            (double X, double Z) image = (Math.Round(imageX, 6), Math.Round(imageZ, 6));
            if (image.Z < best.Z || (image.Z == best.Z && image.X < best.X)) best = image;
        }
        return best;
    }

    /// <summary>For a ring every image of <paramref name="mode"/> carries onto itself, the vertex each vertex
    /// lands on under image <c>k</c>, at index <c>k − 1</c>; null where some image carries the ring onto points
    /// it does not have — a shape on one side of the board, whose images are other shapes.</summary>
    public static int[][]? SelfImage(IReadOnlyList<double[]> ring, string? mode, double cx, double cz)
    {
        var order = Order(mode);
        if (order == 1 || ring.Count < 3) return null;
        var images = new int[order - 1][];
        for (var k = 1; k < order; k++)
        {
            var lands = new int[ring.Count];
            for (var vertex = 0; vertex < ring.Count; vertex++)
            {
                var (x, z) = Point(ring[vertex][0], ring[vertex][1], mode, cx, cz, k);
                lands[vertex] = -1;
                for (var other = 0; other < ring.Count && lands[vertex] < 0; other++)
                    if (Math.Abs(ring[other][0] - x) < 0.01 && Math.Abs(ring[other][1] - z) < 0.01) lands[vertex] = other;
                if (lands[vertex] < 0) return null;
            }
            images[k - 1] = lands;
        }
        return images;
    }

    /// <summary>Whether <paramref name="axis"/> carries an open path onto itself run the other way, each point
    /// landing on the one as far from the other end, to a hundredth of a block: what flows along such a path falls
    /// toward both of its ends at once in the path and its image.</summary>
    public static bool Reverses(IReadOnlyList<(double X, double Z)> path, string axis, double cx, double cz)
    {
        if (path.Count < 2) return false;
        for (var at = 0; at < path.Count; at++)
        {
            var (x, z) = Apply(path[at].X, path[at].Z, axis, cx, cz);
            var (backX, backZ) = path[path.Count - 1 - at];
            if (Math.Abs(x - backX) >= 0.01 || Math.Abs(z - backZ) >= 0.01) return false;
        }
        return true;
    }

    /// <summary>The edge an edge lands on under an image a ring carries onto itself, each named by the vertex
    /// it leaves: a turn keeps the ring's direction and the edge leaves the image of its own first vertex, a
    /// reflection reverses it and the edge leaves the image of its second.</summary>
    public static int ImageEdge(int[] lands, int edge)
    {
        var count = lands.Length;
        var (from, to) = (lands[edge], lands[(edge + 1) % count]);
        return to == (from + 1) % count ? from : to;
    }

    /// <summary>
    /// The <c>k</c>-th orbit image of a <b>cell</b> — the transform every site that fans a footprint owes,
    /// and the one <see cref="Point"/> cannot give it.
    ///
    /// <para>A cell is a unit square, not a position: cell <c>x</c> covers <c>[x, x+1)</c>, so under a
    /// rot_180 about the grid line at 0 its image is the square <c>(-x-1, -x]</c> — cell <c>-1-x</c>, not
    /// <c>-x</c>. Reflecting the cell's index as if it were a point and flooring the result lands one block
    /// short, which is a stamp standing a block from its own mirror image on ground that mirrors correctly.
    /// Reflecting the cell's <em>middle</em> is what makes a corner land on the boundary between two cells
    /// rather than inside one of them.</para>
    /// </summary>
    public static (int X, int Z) Cell(int x, int z, string? mode, double cx, double cz, int k)
        => CellUnder(x, z, (px, pz) => Point(px, pz, mode, cx, cz, k));

    /// <summary>The image of a cell under a single concrete axis, as <see cref="Apply"/> is a point's: the cell
    /// twin for a caller that holds an axis rather than a mode and an image index.</summary>
    public static (int X, int Z) ApplyCell(int x, int z, string axis, double cx, double cz)
        => CellUnder(x, z, (px, pz) => Apply(px, pz, axis, cx, cz));

    private static (int X, int Z) CellUnder(int x, int z, Func<double, double, (double X, double Z)> turn)
    {
        var (px, pz) = turn(x + 0.5, z + 0.5);
        return ((int)Math.Floor(px), (int)Math.Floor(pz));
    }

    /// <summary>The <c>k</c>-th orbit image of an inclusive rectangle <b>of cells</b>: every corner cell taken
    /// through <see cref="Cell"/> and re-bounded, so the image covers exactly as many cells as the source and
    /// a quarter turn swaps its width and depth. The cell twin of <see cref="Rect"/>, which is for a rectangle
    /// whose bounds are positions.</summary>
    public static (int MinX, int MinZ, int MaxX, int MaxZ) CellRect(
        int minX, int minZ, int maxX, int maxZ, string? mode, double cx, double cz, int k)
    {
        (int x, int z)[] corners =
        [
            Cell(minX, minZ, mode, cx, cz, k), Cell(minX, maxZ, mode, cx, cz, k),
            Cell(maxX, minZ, mode, cx, cz, k), Cell(maxX, maxZ, mode, cx, cz, k),
        ];
        int nx = int.MaxValue, nz = int.MaxValue, xx = int.MinValue, xz = int.MinValue;
        foreach (var (x, z) in corners)
        {
            nx = Math.Min(nx, x); nz = Math.Min(nz, z);
            xx = Math.Max(xx, x); xz = Math.Max(xz, z);
        }
        return (nx, nz, xx, xz);
    }

    /// <summary>The <c>k</c>-th orbit image of an axis-aligned rectangle: transform the four corners and
    /// re-bound (a rotation becomes a new AABB). Raw — the caller rounds. For a rectangle of <em>cells</em>
    /// use <see cref="CellRect"/>: flooring this one's output is the off-by-one <see cref="Cell"/>
    /// describes.</summary>
    public static (double MinX, double MinZ, double MaxX, double MaxZ) Rect(
        double minX, double minZ, double maxX, double maxZ, string? mode, double cx, double cz, int k)
        => RectUnder(minX, minZ, maxX, maxZ, (x, z) => Point(x, z, mode, cx, cz, k));

    /// <summary>The image of a rectangle whose bounds are positions under a single concrete axis, as
    /// <see cref="Apply"/> is a point's. Raw — the caller rounds.</summary>
    public static (double MinX, double MinZ, double MaxX, double MaxZ) ApplyRect(
        double minX, double minZ, double maxX, double maxZ, string axis, double cx, double cz)
        => RectUnder(minX, minZ, maxX, maxZ, (x, z) => Apply(x, z, axis, cx, cz));

    /// <summary>The <c>k</c>-th orbit image of a PGM rectangle's bounds, raw like <see cref="Rect"/>; a caller
    /// that stores the image rounds it with <see cref="PgmRectangle.Rounded"/>.</summary>
    public static PgmRectangle Image(PgmRectangle rect, string? mode, double cx, double cz, int k)
    {
        var (minX, minZ, maxX, maxZ) = Rect(rect.MinX, rect.MinZ, rect.MaxX, rect.MaxZ, mode, cx, cz, k);
        return new PgmRectangle(minX, minZ, maxX, maxZ);
    }

    /// <summary>The <c>k</c>-th orbit image of a rectangle of block columns, column by column as
    /// <see cref="CellRect"/> takes it, so the image holds as many columns as the source.</summary>
    public static ColumnRect Image(ColumnRect rect, string? mode, double cx, double cz, int k)
    {
        var (minX, minZ, lastX, lastZ) = CellRect(rect.MinX, rect.MinZ, rect.MaxX - 1, rect.MaxZ - 1, mode, cx, cz, k);
        return new ColumnRect(minX, minZ, lastX + 1, lastZ + 1);
    }

    /// <summary>The <c>k</c>-th orbit image of a block volume: its footprint's image at the same heights.</summary>
    public static BlockCuboid Image(BlockCuboid box, string? mode, double cx, double cz, int k)
    {
        var footprint = Image(box.Footprint, mode, cx, cz, k);
        return new BlockCuboid(footprint.MinX, box.MinY, footprint.MinZ, footprint.MaxX, box.MaxY, footprint.MaxZ);
    }

    private static (double MinX, double MinZ, double MaxX, double MaxZ) RectUnder(
        double minX, double minZ, double maxX, double maxZ, Func<double, double, (double X, double Z)> turn)
    {
        (double x, double z)[] corners = [turn(minX, minZ), turn(minX, maxZ), turn(maxX, minZ), turn(maxX, maxZ)];
        double nx = double.MaxValue, nz = double.MaxValue, xx = double.MinValue, xz = double.MinValue;
        foreach (var (x, z) in corners)
        {
            nx = Math.Min(nx, x); nz = Math.Min(nz, z);
            xx = Math.Max(xx, x); xz = Math.Max(xz, z);
        }
        return (nx, nz, xx, xz);
    }
}
