using PgmStudio.Domain;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Stepwise;

/// <summary>Boards the stepwise tests run on: a half turn about the origin with the drawn part z ≥ 0, and a board
/// drawn whole.</summary>
internal static class StepwiseBoards
{
    public static StepwiseBoard HalfTurn(params Place[] places) =>
        new("half turn", "rot_180", 0, 0, new BlockRect(-20, 0, 20, 30), 0, 32, places);

    public static StepwiseBoard Whole(params Place[] places) =>
        new("whole", null, 0, 0, new BlockRect(-20, -20, 20, 30), 0, 32, places);

    /// <summary>A road line place through <paramref name="knots"/>, each <c>(x, z, height)</c>.</summary>
    public static Place RoadPlace(string id, params (double X, double Z, double Y)[] knots) =>
        new(id, id, PlaceShapes.Line, [.. knots.Select(knot => new[] { knot.X, knot.Z, knot.Y })], Kind: PlaceKinds.Road);
}
