using PgmStudio.Geom;

namespace PgmStudio.Build.Composition.Shapes;

/// <summary>One connected empty space beside or inside a body, within the body's bounds.</summary>
/// <param name="Kind">Whether it is a hole, a bay, a notch or open.</param>
/// <param name="Cells">The cells of the space.</param>
/// <param name="Walls">How many of the four directions the body walls it from.</param>
public sealed record NegativeSpace(string Kind, Columns Cells, int Walls)
{
    /// <summary>The empty spaces <paramref name="body"/> leaves within its own bounds.</summary>
    public static IReadOnlyList<NegativeSpace> Of(Columns body) =>
        [.. Columns.Of(body.Bounds).Except(body).Components().Select(space =>
        {
            var walls = Sides.All.Count(side => space.Shifted(side, 1).Overlaps(body));
            var enclosed = body.Bounds.MarginRound(space.Bounds) > 0;
            return new NegativeSpace(NegativeSpaceKinds.Of(walls, enclosed), space, walls);
        })];
}
