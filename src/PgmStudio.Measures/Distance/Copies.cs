using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>The pieces drawn from one recipe, symmetry images left out.</summary>
public static class Copies
{
    /// <summary>How many turns a placement may take.</summary>
    public const int Turns = 4;

    /// <summary>Every copy of the recipe of <paramref name="piece"/>, or none for an image or a piece without a recipe.</summary>
    public static IReadOnlyList<Piece> Of(Space space, PieceId piece)
    {
        var drawn = space.Once(nameof(Copies), () => space.Record.Pieces.Where(listed => listed is { Id.Image: 0, Recipe: not null })
            .ToLookup(listed => (listed.Id.Kind, listed.Recipe!)));
        return piece.Image == 0 && space.Record.Listed(piece)?.Recipe is { } recipe ? [.. drawn[(piece.Kind, recipe)]] : [];
    }

    /// <summary>A piece and the nearest other copy of its recipe, or null.</summary>
    public static (Piece Piece, Piece Other)? Closest(Space space, PieceId id)
    {
        if (Of(space, id) is not { Count: > 1 } copies) return null;
        var piece = copies.Single(copy => copy.Id == id);
        return (piece, copies.Where(other => other.Id != id).MinBy(other => other.Placement.Frame.Origin.DistanceTo(piece.Placement.Frame.Origin))!);
    }

    /// <summary>Whether a copy of the recipe of <paramref name="id"/> stands at the turn of the copy nearest to it.</summary>
    public static bool LikeNeighbours(Space space, PieceId id) =>
        space.Record.Listed(id)?.Recipe is { } recipe && space.Once($"{nameof(LikeNeighbours)} {id.Kind} {recipe}", () =>
            Of(space, id).Any(copy => Closest(space, copy.Id) is var (piece, other) && piece.Placement.Frame.Turn == other.Placement.Frame.Turn));

    /// <summary>How many turns the copies leave unused while one repeats, or null without a second copy.</summary>
    public static int? Unused(Space space, PieceId id) =>
        Of(space, id) is { Count: > 1 } copies
            ? Math.Min(copies.Count, Turns) - copies.Select(copy => copy.Placement.Frame.Turn).Distinct().Count() : null;

    internal static IReadOnlyList<BlockPlace> At(Space space, Piece piece) =>
        piece.Placement.Frame.Origin is var (x, z) ? [(x, space.Record.BoxOf(piece.Id)?.MinY ?? 0, z)] : [];

    internal static string Words(Piece piece) =>
        $"{piece.Recipe} turned {360 / Turns * Enumerable.Range(0, Turns).First(quarters => Geom.Turns.Quarters(quarters) == piece.Placement.Frame.Turn)} degrees";
}
