using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Build.Recipes.Caves;
using PgmStudio.Build.Recipes.Enclosures;
using PgmStudio.Build.Recipes.Observers;
using PgmStudio.Build.Recipes.ScoreBoxes;
using PgmStudio.Build.Recipes.Markers;
using PgmStudio.Build.Recipes.ControlPoints;
using PgmStudio.Build.Recipes.Cores;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Build.Recipes.ZoneWaters;
using PgmStudio.Build.Recipes.Outlines;
using PgmStudio.Build.Recipes.FlagPosts;
using PgmStudio.Build.Recipes.RedstoneLines;
using PgmStudio.Build.Recipes.IronCubes;
using PgmStudio.Build.Recipes.Walls;
using PgmStudio.Build.Recipes.WoolMonuments;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Build.Recipes.WoolSpawns;
using PgmStudio.Build.Recipes.Clouds;
using PgmStudio.Build.Recipes.Boulders;
using PgmStudio.Build.Recipes.Trees;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Intent;
using PgmStudio.Build.Recipes.Keepers;
using PgmStudio.Build.Recipes.Spawners;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>Every recipe, one a piece word.</summary>
public static class RecipeCatalogue
{
    private static readonly Question[] OfPieces = [Questions.KeptOff, Questions.BlocksKept];

    private static readonly Question[] OfHouses = [Questions.Statement, Questions.KeptOff, Questions.LevelSite, Questions.WayKept, Questions.BlocksKept, Questions.DigDepth];

    private static readonly IReadOnlyList<Recipe> Built =
    [
        new(PieceKinds.Enclosure, [typeof(EnclosureSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<RimSettings>(RimRecipe.Build), Reads: RimSite.Read),
        new(PieceKinds.WoolSpawn, [typeof(WoolSpawnSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<WoolSpawnSettings>(WoolSpawnRecipe.Build), Reads: SiteReadings.OnRoomFloor, Notes: FormOperations.Noted),
        new(PieceKinds.SpawnPoint, [typeof(PadSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<PadSettings>(PadRecipe.Build), Reads: SiteReadings.OnRoomFloor, Notes: FormOperations.Noted),
        new(PieceKinds.WoolMonument, [typeof(WoolMonumentSettings)], RecipeSize.Fixed, RecipeForm.BlockList, Build: RecipeBuild.By<WoolMonumentSettings>(WoolMonumentRecipe.Build), Reads: SiteReadings.OnRoomFloor),
        new(PieceKinds.Wall, [typeof(WallStructure)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<WallSettings>(WallRecipe.Build), Reads: WallSite.Read),
        new(PieceKinds.IronCube, [typeof(CubeSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<CubeSettings>(IronCubeRecipe.Build), Reads: SiteReadings.OnLaidGround),
        new(PieceKinds.Chest, [typeof(ChestSettings), typeof(ChestPiece)], RecipeSize.Fixed, RecipeForm.BlockList, Build: RecipeBuild.By<ChestSettings>(ChestRecipe.Build), Reads: ChestSite.Read, Asks: OfPieces, Notes: PieceOperations.Noted),
        new(PieceKinds.RedstoneLine, [typeof(LineSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<LineSettings>(RedstoneLineRecipe.Build)),
        new(PieceKinds.Outline, [typeof(BuildIntent)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<OutlineSettings>(OutlineRecipe.Build), Reads: OutlineSite.Read),
        new(PieceKinds.ZoneWater, [typeof(BuildIntent)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<ZoneWaterSettings>(ZoneWaterRecipe.Build), Reads: ZoneWaterSite.Read),
        new(PieceKinds.Destroyable, [typeof(DestroyableSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<DestroyableSettings>(DestroyableRecipe.Build)),
        new(PieceKinds.Core, [typeof(CoreSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<CoreSettings>(CoreRecipe.Build)),
        new(PieceKinds.ControlPoint, [typeof(ControlPointSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<ControlPointSettings>(ControlPointRecipe.Build), Reads: ControlPointSite.Read),
        new(PieceKinds.FlagPost, [typeof(BannerSettings)], RecipeSize.Fixed, RecipeForm.BlockList, Build: RecipeBuild.By<BannerSettings>(FlagPostRecipe.Build)),
        new(PieceKinds.Marker, [typeof(MarkerSettings)], RecipeSize.Fixed, RecipeForm.Shapes, Build: RecipeBuild.By<MarkerSettings>(MarkerRecipe.Build), Reads: MarkerSite.Read, Notes: FormOperations.Noted),
        new(PieceKinds.Spawner, [typeof(SpawnerSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<SpawnerSettings>(SpawnerRecipe.Build)),
        new(PieceKinds.Keeper, [typeof(KeeperSettings)], RecipeSize.Fixed, RecipeForm.BlockList, Build: RecipeBuild.By<KeeperSettings>(KeeperRecipe.Build), Reads: SiteReadings.OnRoomFloor),
        new(PieceKinds.ScoreBox, [typeof(ScoreBoxIntent)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<ScoreBoxSettings>(ScoreBoxRecipe.Build), Reads: ScoreBoxSite.Read),
        new(PieceKinds.Paint, [typeof(MapPaint), typeof(PaintRules)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.Carve, [typeof(CarveSpec)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true, Build: RecipeBuild.By<CarveSettings>(CarveRecipe.Build), Reads: CarveSite.Read),
        new(PieceKinds.Fluid, [typeof(FluidPiece), typeof(StackedWater)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true, Build: RecipeBuild.By<FluidSettings>(FluidRecipe.Build), Reads: FluidSite.Read, Notes: FluidOperations.Noted),
        new(PieceKinds.Path, [typeof(PaintRules)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.House, [typeof(HousePiece), typeof(RoomSettings)], RecipeSize.Scalable, RecipeForm.Shapes, Build: RecipeBuild.By<HouseSettings>(HouseRecipe.Build), Reads: HouseSite.Read, Asks: OfHouses, Notes: HouseOperations.Noted, SaysOfTheRefused: true),
        new(PieceKinds.Boulder, [typeof(BoulderPiece)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true, Build: RecipeBuild.By<BoulderSettings>(BoulderRecipe.Build), Reads: BoulderSite.Read, Asks: OfPieces, Notes: PieceOperations.Noted),
        new(PieceKinds.Tree, [typeof(TreePiece)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true, Build: RecipeBuild.By<TreeSettings>(TreeRecipe.Build), Reads: TreeSite.Read, Asks: OfPieces, Notes: PieceOperations.Noted),
        new(PieceKinds.Object, [typeof(RecipedPiece)], RecipeSize.Fixed, RecipeForm.BlockList, Build: RecipeBuild.By<BlocksRecipe>(StatedRecipe.Build), Reads: StatedSite.Read, Asks: OfPieces, Notes: PieceOperations.Noted),
        new(PieceKinds.Flora, [typeof(PaintRules)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
        new(PieceKinds.Cloud, [typeof(CloudPiece)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true, Build: RecipeBuild.By<CloudSettings>(CloudRecipe.Build), Reads: CloudSite.Read, Asks: OfPieces, Notes: PieceOperations.Noted),
        new(PieceKinds.Observer, [typeof(ObserverIntent)], RecipeSize.Fixed, RecipeForm.BlockList, Build: RecipeBuild.By<ObserverSettings>(ObserverRecipe.Build), Reads: ObserverSite.Read, Notes: FormOperations.Noted),
        new(PieceKinds.Soil, [typeof(MapPaint)], RecipeSize.Scalable, RecipeForm.BlockList),
        new(PieceKinds.Biome, [typeof(BiomeField)], RecipeSize.Scalable, RecipeForm.SeededFunction, Seeded: true),
    ];

    /// <summary>The recipe of every piece word, each of which a sketch may draw as part of its ground.</summary>
    public static readonly IReadOnlyList<Recipe> All =
    [
        .. PieceKinds.All.Select(word => Built.SingleOrDefault(recipe => recipe.Word == word) is { } built
            ? built with { Settings = [.. built.Settings, typeof(GroundSettings)] }
            : new Recipe(word, [typeof(GroundSettings)], RecipeSize.Scalable, RecipeForm.Shapes)),
    ];

    private static readonly IReadOnlyDictionary<string, Recipe> ByWord = All.ToDictionary(recipe => recipe.Word, StringComparer.Ordinal);

    /// <summary>The recipe of a piece word; a word without one throws.</summary>
    public static Recipe Of(string word) => ByWord.TryGetValue(word, out var recipe)
        ? recipe : throw new ArgumentException($"no recipe builds a '{word}'", nameof(word));

    /// <summary>The recipe that builds <paramref name="piece"/>: one the document states is built alike under every label.</summary>
    public static Recipe Of(Piece piece) => Of(piece.Settings is RecipedPiece { Blocks: not null } ? PieceKinds.Object : piece.Id.Kind);

    /// <summary>The stamp of <paramref name="piece"/>; settings the recipe does not build from throw.</summary>
    /// <param name="piece">What to build, in its material.</param>
    /// <param name="settings">What it builds from, or null for the statement of the piece.</param>
    public static Stamp Build(Piece piece, object? settings = null)
    {
        var build = Of(piece).Build ?? throw new ArgumentException($"the recipe of a '{piece.Id.Kind}' builds nothing yet", nameof(piece));
        var stated = settings ?? piece.Settings;
        if (!build.From.IsInstanceOfType(stated))
            throw new ArgumentException($"{piece.Id} is built from {build.From.Name} and got {stated?.GetType().Name ?? "no settings"}", nameof(settings));
        BlockState? material = Blocks.FromMaterial(piece.Material) is { } block ? block : null;
        if (build.NeedsMaterial && material is null)
            throw new ArgumentException($"{piece.Id} is built in a material and has {piece.Material ?? "none"}", nameof(piece));
        return build.Of(stated!, material);
    }

    /// <summary><paramref name="piece"/>, whose settings are of its recipe's type; any other piece throws.</summary>
    public static Piece Checked(Piece piece) => Of(piece).Settings.Any(type => type.IsInstanceOfType(piece.Settings))
        ? piece : throw new ArgumentException($"{piece.Id} carries {piece.Settings?.GetType().Name ?? "no settings"}", nameof(piece));
}
