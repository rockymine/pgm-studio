using PgmStudio.Build.Brushes;
using PgmStudio.Build.Dressing;
using PgmStudio.World;

namespace PgmStudio.Build.Change;

/// <summary>Builds what is carved out of the ground.</summary>
public static class CarveOperations
{
    /// <summary>Cuts one tunnel, chamber or shaft; protected ground, game pieces and things stay.</summary>
    public static void Carve(BuildSite site, Piece piece, CarveSpec cut) =>
        CaveCarver.Carve(site.World, site.Log, piece.Id, cut,
            (x, z) => site.Terrain.Ground.TryGetValue((x, z), out var top) ? top : null,
            (x, y, z) => site.Protected.Contains(x, z) || site.Held(x, y, z), site.Map.Fold.Canonical);
}
