using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Every recipe, one a piece word.</summary>
public static class RecipeCatalogue
{
    /// <summary>The recipes of every word the piece list holds.</summary>
    public static readonly IReadOnlyList<Recipe> All =
    [
        new(PieceKinds.WoolRoom, typeof(WoolIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.WoolSpawn, typeof(WoolIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Spawn, typeof(SpawnIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.SpawnPoint, typeof(SpawnIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Wall, typeof(WallStructure), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.IronCube, typeof(CubeSettings), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Chest, typeof(ChestSettings), RecipeSize.Fixed, RecipeForm.BlockList),
        new(PieceKinds.RedstoneLine, typeof(RedstoneLine), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Outline, typeof(BuildIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Destroyable, typeof(DestroyableIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Core, typeof(CoreIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.ControlPoint, typeof(ControlPointIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.FlagPost, typeof(BannerSettings), RecipeSize.Fixed, RecipeForm.BlockList),
        new(PieceKinds.Marker, typeof(MarkerSettings), RecipeSize.Fixed, RecipeForm.Shapes),
        new(PieceKinds.Spawner, typeof(SpawnerIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.ScoreBox, typeof(ScoreBoxIntent), RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Observer, typeof(ObserverIntent), RecipeSize.Fixed, RecipeForm.BlockList),
    ];

    private static readonly IReadOnlyDictionary<string, Recipe> ByWord = All.ToDictionary(recipe => recipe.Word, StringComparer.Ordinal);

    /// <summary>The recipe of a piece word; a word without one throws.</summary>
    public static Recipe Of(string word) => ByWord.TryGetValue(word, out var recipe)
        ? recipe : throw new ArgumentException($"no recipe builds a '{word}'", nameof(word));

    /// <summary><paramref name="piece"/>, whose settings are of its recipe's type; any other piece throws.</summary>
    public static Piece Checked(Piece piece) => Of(piece.Id.Kind).Settings.IsInstanceOfType(piece.Settings)
        ? piece : throw new ArgumentException($"{piece.Id} carries {piece.Settings?.GetType().Name ?? "no settings"}", nameof(piece));
}
