using PgmStudio.Build.Brushes;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Every recipe, one a piece word.</summary>
public static class RecipeCatalogue
{
    private static readonly IReadOnlyList<Recipe> Built =
    [
        new(PieceKinds.Enclosure, [typeof(EnclosureSettings)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.WoolRoom, [typeof(WoolIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.WoolSpawn, [typeof(WoolIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Spawn, [typeof(SpawnIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.SpawnPoint, [typeof(SpawnIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Wall, [typeof(WallStructure)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.IronCube, [typeof(CubeSettings)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Chest, [typeof(ChestSettings), typeof(ChestProp)], RecipeSize.Fixed, RecipeForm.BlockList),
        new(PieceKinds.RedstoneLine, [typeof(RedstoneLine)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Outline, [typeof(BuildIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Destroyable, [typeof(DestroyableIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Core, [typeof(CoreIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.ControlPoint, [typeof(ControlPointIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.FlagPost, [typeof(BannerSettings)], RecipeSize.Fixed, RecipeForm.BlockList),
        new(PieceKinds.Marker, [typeof(MarkerSettings)], RecipeSize.Fixed, RecipeForm.Shapes),
        new(PieceKinds.Spawner, [typeof(SpawnerIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.ScoreBox, [typeof(ScoreBoxIntent)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Paint, [typeof(MapPaint)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.Carve, [typeof(CarveSpec)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.Fluid, [typeof(FluidProp), typeof(StackedWater)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.Stroke, [typeof(StrokeProp)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.House, [typeof(HouseProp)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Boulder, [typeof(BoulderProp)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.Tree, [typeof(TreeProp)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.Schematic, [typeof(SchematicProp)], RecipeSize.Fixed, RecipeForm.BlockList),
        new(PieceKinds.Flora, [typeof(FloraProp)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.Cloud, [typeof(CloudProp)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.Snow, [typeof(MapPaint)], RecipeSize.Scalable, RecipeForm.Shapes),
        new(PieceKinds.Observer, [typeof(ObserverIntent)], RecipeSize.Fixed, RecipeForm.BlockList),
        new(PieceKinds.Soil, [typeof(MapPaint)], RecipeSize.Scalable, RecipeForm.BlockList),
        new(PieceKinds.Biome, [typeof(BiomeField)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
    ];

    /// <summary>The recipe of every piece word, each of which a sketch may draw as part of its ground.</summary>
    public static readonly IReadOnlyList<Recipe> All =
    [
        .. PieceKinds.All.Select(word => Built.SingleOrDefault(recipe => recipe.Word == word) is { } built
            ? built with { Settings = [.. built.Settings, typeof(BuildGround)] }
            : new Recipe(word, [typeof(BuildGround)], RecipeSize.Scalable, RecipeForm.Shapes)),
    ];

    private static readonly IReadOnlyDictionary<string, Recipe> ByWord = All.ToDictionary(recipe => recipe.Word, StringComparer.Ordinal);

    /// <summary>The recipe of a piece word; a word without one throws.</summary>
    public static Recipe Of(string word) => ByWord.TryGetValue(word, out var recipe)
        ? recipe : throw new ArgumentException($"no recipe builds a '{word}'", nameof(word));

    /// <summary><paramref name="piece"/>, whose settings are of its recipe's type; any other piece throws.</summary>
    public static Piece Checked(Piece piece) => Of(piece.Id.Kind).Settings.Any(type => type.IsInstanceOfType(piece.Settings))
        ? piece : throw new ArgumentException($"{piece.Id} carries {piece.Settings?.GetType().Name ?? "no settings"}", nameof(piece));
}
