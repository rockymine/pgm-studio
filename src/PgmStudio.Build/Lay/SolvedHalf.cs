using PgmStudio.Geom;

namespace PgmStudio.Build.Lay;

/// <summary>Where the drawn half stands on each image once its heights are solved, which no reader can state before.</summary>
/// <param name="fold">The symmetry of the board.</param>
internal sealed class SolvedHalf(Fold fold)
{
    private readonly IReadOnlyList<Frame> frames = fold.Copies;

    /// <summary>The number of each image beyond the drawn one.</summary>
    public IEnumerable<int> Further => Enumerable.Range(1, frames.Count);

    /// <summary>The column <paramref name="solved"/> stands in on <paramref name="image"/>.</summary>
    public Column On(Column solved, int image) => frames[image - 1].ToMap(solved);

    /// <summary>The point <paramref name="x"/>, <paramref name="z"/> stands at on <paramref name="image"/>.</summary>
    public (double X, double Z) On(double x, double z, int image) => frames[image - 1].ToMap(x, z);
}
