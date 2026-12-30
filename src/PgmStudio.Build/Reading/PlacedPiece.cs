using PgmStudio.Build.Reading;
using PgmStudio.Measures;
using PgmStudio.Build.Brushes;
using PgmStudio.Geom;
using System.Reflection;
using System.Text.Json.Serialization;
using PgmStudio.Intent;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.World;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>One thing an author placed on the map, set on every image of the symmetry.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(FluidPiece), PieceKinds.Fluid)]
[JsonDerivedType(typeof(TreePiece), PieceKinds.Tree)]
[JsonDerivedType(typeof(BoulderPiece), PieceKinds.Boulder)]
[JsonDerivedType(typeof(HousePiece), PieceKinds.House)]
[JsonDerivedType(typeof(ChestPiece), PieceKinds.Chest)]
[JsonDerivedType(typeof(CloudPiece), PieceKinds.Cloud)]
[JsonDerivedType(typeof(ObjectPiece), PieceKinds.Object)]
[JsonDerivedType(typeof(BridgePiece), StatedRecipes.Bridge)]
public abstract record PlacedPiece
{
    /// <summary>Stable id, so a canvas can select, move and delete one piece among many.</summary>
    public string Id { get; init; } = "";

    /// <summary>The layer whose surface the piece rests on, or null for the top one.</summary>
    public string? Layer { get; init; }

    /// <summary>Every kind a dressing document names, in the order the codec declares them.</summary>
    public static IReadOnlyList<string> Kinds => [.. Declared.Keys];

    /// <summary>The <see cref="PieceKinds"/> word of the pieces a placement is read into.</summary>
    public static string PieceOf(PlacedPiece piece) => StatedRecipes.KindOf(DeclaredAs(piece));

    private protected static string DeclaredAs(PlacedPiece piece) => Declared.First(pair => pair.Value.GetType() == piece.GetType()).Key;

    private protected static PlacedPiece Blank(string kind) => Declared.GetValueOrDefault(kind) ?? Declared[PieceKinds.Object];

    private static readonly Dictionary<string, PlacedPiece> Declared =
        typeof(PlacedPiece).GetCustomAttributes<JsonDerivedTypeAttribute>()
            .Where(derived => derived.TypeDiscriminator is string)
            .ToDictionary(derived => (string)derived.TypeDiscriminator!,
                          derived => (PlacedPiece)Activator.CreateInstance(derived.DerivedType)!);
}

/// <summary>A piece placed at one column: its anchor, its turn and its height, the one stored placement every point piece shares.</summary>
public interface IPointPlacement : IStatedHeight
{
    /// <summary>The turns a placement may state, in degrees clockwise.</summary>
    static readonly IReadOnlyList<int> Turns = [0, 90, 180, 270];

    /// <summary>The anchor column's x.</summary>
    int X { get; }

    /// <summary>The anchor column's z.</summary>
    int Z { get; }

    /// <summary>Its turn about its anchor in degrees, clockwise as the canvas draws it: 0, 90, 180 or 270.</summary>
    int Turn { get; }

    /// <summary>The absolute course its height states, or null.</summary>
    int? Course { get; }
}

/// <summary>What a point placement says as a frame.</summary>
public static class PointPlacements
{
    /// <summary>The frame of the piece as its author placed it: its anchor column and its turn.</summary>
    public static Frame ToFrame(this IPointPlacement point) => new((point.X, point.Z), Turns.Quarters(point.Turn / 90));
}

/// <summary>A channel, a pool or a basin of water or lava, and the bed that is cut under it.</summary>
public sealed record FluidPiece : PlacedPiece
{
    /// <summary>What the fluid is: a channel, a pool or a basin.</summary>
    public FluidShape Shape { get; init; } = FluidShape.Channel;

    /// <summary>Where it lies: the <c>polyline</c> a channel runs along, or the rectangle, polygon or ellipse of a pool or basin.</summary>
    public StatedOutline? Outline { get; init; }

    /// <summary>The points a channel runs through; empty for a pool or a basin.</summary>
    [JsonIgnore] public IReadOnlyList<double[]> Line => Shape == FluidShape.Channel ? Outline?.Vertices ?? [] : [];

    private Shape? Drawn => Outline is null ? null : OutlineReader.ShapeOf(Outline);

    /// <summary>How far in from the shore a pool reaches its full depth, in blocks; 3 where it does not say.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Shallows { get; init; }

    /// <summary>How deep the bed is cut below the line on the centerline, in blocks. The bed rises to a
    /// single block at the shore, so the fill sits in a bowl rather than a walled trench.</summary>
    public double Depth { get; init; } = 2;

    /// <summary>The height the fluid stands at, or null to take it from the ground it crosses.</summary>
    public double? Level { get; init; }


    /// <summary>What fills the bed: water, or lava, which a walk reads as ground nobody stands on.</summary>
    public Fluid Fluid { get; init; } = Fluid.Water;

    /// <summary>The frame of the fluid as drawn, its origin at the first point of its line or outline.</summary>
    public Frame ToFrame() => Drawn?.Points is [var first, ..]
        ? new Frame(Column.Holding(first[0], first[1])) : default;

    /// <summary>The block the bed is filled with.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int FluidBlock => Fluid == Fluid.Lava ? Minecraft.Palette.Blocks.StationaryLava : Minecraft.Palette.Blocks.StationaryWater;
}

/// <summary>What a <see cref="FluidPiece"/>'s bed is filled with.</summary>
public enum Fluid
{
    Water,
    Lava,
}

/// <summary>A piece that names its recipe in <see cref="DressingDoc.Recipes"/>.</summary>
[JsonSchemaFlatten]
public abstract record RecipedPiece : PlacedPiece, IPointPlacement
{
    /// <summary>Another number is another tree, boulder or house of one recipe.</summary>
    public uint Seed { get; init; }

    /// <summary>The anchor column's x; a house of drawn wings states none.</summary>
    [JsonPropertyName("x"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? StatedX { get; init; }

    /// <summary>The anchor column's z; a house of drawn wings states none.</summary>
    [JsonPropertyName("z"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? StatedZ { get; init; }

    /// <inheritdoc/>
    [JsonIgnore] public int X { get => StatedX ?? 0; init => StatedX = value; }

    /// <inheritdoc/>
    [JsonIgnore] public int Z { get => StatedZ ?? 0; init => StatedZ = value; }

    /// <inheritdoc/>
    public int Turn { get; init; }

    /// <inheritdoc/>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <inheritdoc cref="IPointPlacement.Course"/>
    [JsonIgnore] public int? Course => Height is Height.Absolute absolute ? absolute.Y : null;

    /// <summary>The recipe's key in <see cref="DressingDoc.Recipes"/>.</summary>
    [JsonPropertyName("recipe")] public string RecipeKey { get; init; } = "";

    /// <summary>Whether it is copied onto every side of the symmetry, as one stating nothing is; false stands it once.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Mirrors { get; init; }

    /// <summary>The spawn or wool a house stands for, or the standard piece an object takes the place of.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? For { get; init; }

    /// <summary>Its recipe where that is one of blocks, resolved when the document was read.</summary>
    [JsonIgnore] public BlocksRecipe? Blocks { get; init; }

    /// <summary>The kind the piece states, one of <see cref="StatedRecipes.Kinds"/>.</summary>
    [JsonIgnore] public string StatedKind => DeclaredAs(this);

    /// <summary>A piece of <paramref name="kind"/> built of <paramref name="blocks"/>.</summary>
    public static RecipedPiece Of(string kind, BlocksRecipe blocks) => (RecipedPiece)Blank(kind) with { Blocks = blocks };
}

/// <summary>One tree at its placement.</summary>
public sealed record TreePiece : RecipedPiece
{
    /// <summary>Its form where the recipe is no recipe of blocks, resolved when the document was read.</summary>
    [JsonIgnore] public TreeStyle Style { get; init; } = new();
}

/// <summary>One object at its placement, built of a recipe of blocks.</summary>
public record ObjectPiece : RecipedPiece
{
    /// <summary>The paint of a standard piece's replacement, a key in <see cref="DressingDoc.Paints"/>; its team tint takes its colour.</summary>
    [JsonPropertyName("paint")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PaintKey { get; init; }

    /// <summary>The paint <see cref="PaintKey"/> names, resolved when the document was read.</summary>
    [JsonIgnore] public IReadOnlyList<PaintRuleJson> Paint { get; init; } = [];

    /// <summary>Whether it stands for a standard piece, which places it.</summary>
    [JsonIgnore] public bool Replaces => For is { } word && StandardPieces.All.Contains(word);
}

/// <summary>An object a road is led across.</summary>
public sealed record BridgePiece : ObjectPiece;

/// <summary>One chest and what is in it, its front looking north before its turn, fanned like every piece.</summary>
public sealed record ChestPiece : PlacedPiece, IPointPlacement
{
    /// <summary>Stored for a chest and read by nothing.</summary>
    public uint Seed { get; init; }

    /// <inheritdoc/>
    [JsonRequired]
    public int X { get; init; }

    /// <inheritdoc/>
    [JsonRequired]
    public int Z { get; init; }

    /// <inheritdoc/>
    public int Turn { get; init; }

    /// <inheritdoc/>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <inheritdoc cref="IPointPlacement.Course"/>
    [JsonIgnore] public int? Course => Height is Height.Absolute absolute ? absolute.Y : null;

    /// <summary>What is in it, at most <see cref="ChestItem.Slots"/> stacks. A stack stating a slot takes that
    /// slot; the rest fill the free slots in order.</summary>
    public IReadOnlyList<ChestItem> Items { get; init; } = [];
}

/// <summary>One stack in a chest: a 1.8 item id (<c>minecraft:bow</c>, or <c>bow</c>), how many, its damage
/// value, and its enchantments by PGM's names (<c>power</c>, <c>infinity</c>, <c>sharpness</c>, …) or by
/// the game's numbers.</summary>
public sealed record ChestItem
{
    /// <summary>A single chest's slots.</summary>
    public const int Slots = 27;

    /// <summary>Which slot, 0 at the top left and 26 at the bottom right, or null for the next free one.</summary>
    public int? Slot { get; init; }

    /// <summary>The game's item name, such as <c>minecraft:arrow</c>.</summary>
    public string Item { get; init; } = "";

    /// <summary>How many the stack holds.</summary>
    public int Count { get; init; } = 1;

    /// <summary>The item's damage value, which names a variant for blocks.</summary>
    public int Damage { get; init; }

    /// <summary>The enchantments the stack carries.</summary>
    public IReadOnlyList<ChestEnchantment> Enchantments { get; init; } = [];
}

/// <summary>An enchantment on a chest's stack: by PGM's name or the game's number, and its level.</summary>
public sealed record ChestEnchantment
{
    /// <summary>PGM's enchantment name or the game's number.</summary>
    public string Name { get; init; } = "";

    /// <summary>The enchantment's level.</summary>
    public int Level { get; init; } = 1;
}

/// <summary>One boulder at its placement.</summary>
public sealed record BoulderPiece : RecipedPiece
{
    /// <summary>Its form where the recipe is no recipe of blocks, resolved when the document was read.</summary>
    [JsonIgnore] public BoulderStyle Style { get; init; } = new();
}

/// <summary>One cumulus cloud in glass, its flat base at its height: a <see cref="CloudForm"/>'s lobes at <see cref="Size"/>.</summary>
public sealed record CloudPiece : PlacedPiece, IPointPlacement
{
    /// <summary>The roll of the cloud: another number is another cloud of the same size.</summary>
    public uint Seed { get; init; }

    /// <inheritdoc/>
    [JsonRequired]
    public int X { get; init; }

    /// <inheritdoc/>
    [JsonRequired]
    public int Z { get; init; }

    /// <inheritdoc/>
    public int Turn { get; init; }

    /// <inheritdoc/>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Height? Height { get; init; }

    /// <inheritdoc cref="IPointPlacement.Course"/>
    [JsonIgnore] public int? Course => Height is Height.Absolute absolute ? absolute.Y : null;

    public CloudForm Form { get; init; } = CloudForm.Heap;

    /// <summary>How far the main lobe spans from the cloud's middle, in blocks; every other lobe keeps its
    /// proportion to it.</summary>
    public double Size { get; init; } = 9;

    /// <summary>That span held to the range a cloud is built at.</summary>
    [JsonIgnore] public double Reach => Math.Clamp(Size, MinSize, MaxSize);

    /// <summary>The smallest and largest main-lobe span a cloud is built at, in blocks.</summary>
    public const double MinSize = 4, MaxSize = 24;
}

/// <summary>A house: drawn in touching wings, or placed at a column and built of a recipe of blocks.</summary>
public sealed record HousePiece : RecipedPiece
{
    /// <summary>The rectangles the building stands on, which meet along a whole edge and never overlap.</summary>
    public IReadOnlyList<AuthoredWing> Wings { get; init => field = value ?? []; } = [];

    /// <summary>The wall the door is cut through, or null for the middle of a long side.</summary>
    public Side? Front { get; init; }

    /// <summary>Its form, read by its key.</summary>
    [JsonIgnore] public HouseStyle Style { get; init; } = new();

    /// <summary>The key of its paint in <see cref="DressingDoc.Paints"/>, or null for plain oak.</summary>
    [JsonPropertyName("paint"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? PaintKey { get; init; }

    /// <summary>The paint rules laid over it, read by their key.</summary>
    [JsonIgnore] public IReadOnlyList<PaintRuleJson> Paint { get; init; } = [];

    /// <summary>The plan this piece stamps, or null where <see cref="Check"/> refuses.</summary>
    public BuildingPlan? Plan() => Check().Refuses ? null : Read();

    /// <summary>What is wrong with the building: a refusal where it cannot be raised, else every complaint about it.</summary>
    public Findings Check(IReadOnlyList<StatedRule>? rules = null)
    {
        if (HouseFields.Wings.Of(this).ToList() is { Count: > 0 } wingless) return new(wingless);
        for (var index = 0; index < Wings.Count; index++)
        {
            var wing = index.ToString();
            if (CornersOf(Wings[index]) is not { } corners)
                return Findings.Of(new Finding(HousePieceRules.WingWithoutInside,
                    $"wing {wing} is not two corners with an x and a z each",
                    Field: "wings", Subjects: [wing]));
            var footprint = Between(corners);
            if (footprint.ShortSide >= RoomFrames.LeastWing) continue;
            return Findings.Of(new Finding(HousePieceRules.WingWithoutInside,
                $"wing {wing} is {footprint.Width} by {footprint.Depth} blocks, less than {RoomFrames.LeastWing} blocks across its shorter side",
                Field: "wings", Subjects: [wing]));
        }

        var plan = Read()!;
        var stated = plan.Wings.Select((wing, index) => new StatedRect(LayoutRoles.Wing, wing.Rect, wing.RidgeAlongX, $"{index}"))
            .Append(new StatedRect(LayoutRoles.HouseGround, plan.Bounds, Covers: plan.Cells));
        return new Findings([.. StatedCheck.Of(stated, field: "wings", rules: rules), .. WingJoints.Check(plan, rules)]);
    }

    /// <summary>The wings as drawn, with nothing judged — what both of the two above read.</summary>
    private BuildingPlan? Read()
    {
        if (Wings.Count == 0) return null;
        var wings = new List<Wing>(Wings.Count);
        foreach (var authored in Wings)
        {
            if (CornersOf(authored) is not { } corners) return null;
            wings.Add(new Wing(Between(corners), authored.Spec));
        }
        return new BuildingPlan(wings);
    }

    private static IReadOnlyList<double[]>? CornersOf(AuthoredWing? wing) =>
        wing?.Corners is [{ Length: >= 2 }, { Length: >= 2 }, ..] corners ? corners : null;

    private static ColumnRect Between(IReadOnlyList<double[]> corners) =>
        ColumnRect.Around(corners.Take(2).Select(corner => Column.Holding(corner[0], corner[1])));
}
