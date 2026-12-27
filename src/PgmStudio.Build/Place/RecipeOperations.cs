using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>Builds every piece that has a recipe, in four steps: read the site and build, ask, lay, note.</summary>
public static class RecipeOperations
{
    /// <summary>Lays a piece and its copies, or none of them and an answer.</summary>
    /// <param name="site">The site.</param>
    /// <param name="copies">The piece as drawn, then its copies.</param>
    /// <param name="operation">What its steps do, a <see cref="BuildOperations"/> word.</param>
    public static void Lay(BuildSite site, IReadOnlyList<Piece> copies, string operation)
    {
        var recipe = RecipeCatalogue.Of(copies[0]);
        List<ReadyPiece> ready = [.. copies.Where(site.HoldsItsParent).Select(site.Read).OfType<ReadyPiece>()];
        if (copies[0].Id.Kind == PieceKinds.Tree)
            ready = [.. ready.Select(tree => tree with { Piece = tree.Piece with { Id = copies.First(first => first.Placement.Frame.Origin == tree.Piece.Placement.Frame.Origin).Id } })];
        if (!new Placing(site, copies, ready).Passes(recipe)) return;
        foreach (var piece in ready) site.Place(piece, operation);
        recipe.Notes?.Invoke(site, copies, ready);
    }
}
