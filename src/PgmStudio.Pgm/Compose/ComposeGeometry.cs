using PgmStudio.Geom;

namespace PgmStudio.Pgm.Compose;

/// <summary>
/// Fanned-board geometry: a rect's orbit image under a symmetry mode's axes.
/// </summary>
public static class ComposeGeometry
{
    /// <summary>The k-th orbit image of a rect: identity at k=0, the mode's concrete orbit axes for
    /// k=1..order-1 — matching <see cref="Boards.ContactGraph.FanRect"/> (unlike the k-agnostic
    /// <see cref="Symmetry.Rect"/>).</summary>
    internal static (double X1, double Z1, double X2, double Z2) FanImage(
        double x1, double z1, double x2, double z2, string[] axes, int k)
    {
        if (k == 0) return (x1, z1, x2, z2);
        (double x, double z)[] corners = [(x1, z1), (x1, z2), (x2, z1), (x2, z2)];
        var axis = axes[k - 1];
        var image = PgmRectangle.Around(corners.Select(c => Symmetry.Apply(c.x, c.z, axis, 0, 0)));
        return (image.MinX, image.MinZ, image.MaxX, image.MaxZ);
    }
}
