using PgmStudio.Build.Place;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using PgmStudio.Geom;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Reading;

namespace PgmStudio.Build.Reading;

/// <summary>The decoration a map carries: everything the author placed, in order.</summary>
public sealed record DressingDoc
{
    /// <summary>The placements, in the order they were placed. The order is read rather than decorative: the
    /// pass runs a kind at a time and a piece meets the claims of everything placed before it, so where a piece
    /// sits in this list is part of what it is allowed to stand on.</summary>
    public List<PlacedPiece> Pieces { get; init; } = [];

    /// <summary>The recipes this document's placements name, by key — what a tree, a boulder or a building is
    /// made of, stated once however many placements wear it. A library row is pulled in here and the key is
    /// what the placements carry (<see cref="PieceRecipe"/>).</summary>
    public Dictionary<string, PieceRecipe> Recipes { get; init; } = [];

    /// <summary>The paints of its houses, by the key a house names one by.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, IReadOnlyList<PaintRuleJson>>? Paints { get; init; }

    /// <summary>The map's placement lines, laid over the studio's; null for none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<PlacementRuleJson>? Placement { get; init; }

    /// <summary>Nothing placed — what a map that never opened the phase carries, and what makes the pass a
    /// no-op rather than a walk over an empty world.</summary>
    public static DressingDoc Empty { get; } = new();
}

/// <summary>What a dressing document, or one placement in it, cannot be read for.</summary>
public sealed class DressingParseException(Finding finding) : Exception(finding.Message)
{
    public DressingParseException(string subject, string? field, string detail)
        : this(new Finding(DressingRules.UnreadableField, field is null ? $"{subject} {detail}" : $"`{field}` of {subject} {detail}",
            Field: field, Subjects: [subject])) { }

    public string Subject => Finding.Subjects is [var subject, ..] ? subject : "";
    public string? Field => Finding.Field;

    /// <summary>The refusal, naming the placement and the field.</summary>
    public Finding Finding { get; } = finding;
}

/// <summary>
/// Serialization for placed dressing. The JSON <b>is</b> the record graph round-tripped, the same contract
/// <see cref="TerrainThemeJson"/> holds for a theme: what the canvas writes is the wire format the pass
/// deserializes, so there is no second model of a piece to fall out of step with this one.
///
/// <para>Pieces are polymorphic on a <c>kind</c> discriminator (<see cref="PlacedPiece"/>), which is what lets
/// one list hold a path, a tree and an area without the reader having to sort them first.</para>
///
/// <para>A document that does not parse throws <see cref="DressingParseException"/> naming the piece and the
/// field, rather than being read as though it had no pieces — a hand-edited or generated blob with one bad
/// field must not cost the whole map its dressing.</para>
/// </summary>
public static class DressingJson
{
    /// <summary>Canonical options: camelCase names, compact, enums by name — a form written by hand or read in
    /// a diff should say <c>"cairn"</c>, not <c>3</c>. <see cref="JsonSerializerOptions.AllowOutOfOrderMetadataProperties"/>
    /// reads a piece's or a material's <c>kind</c> wherever it falls in the object rather than only as the first
    /// key — a discriminator's position is a serialization detail, not something an author authoring by hand
    /// should have to get right.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        AllowOutOfOrderMetadataProperties = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { LeaveOutNulls } },
    };

    private static void LeaveOutNulls(JsonTypeInfo type)
    {
        if (type.Type != typeof(StatedOutline)) return;
        foreach (var property in type.Properties) property.ShouldSerialize = (_, value) => value is not null;
    }

    /// <summary>The document, with every placement naming its recipe. A document assembled in code carries its
    /// recipes on the placements and no registry; writing it names them, identical recipes collapsing onto one
    /// key, so what is stored is always referenced however it was built.</summary>
    public static string Serialize(DressingDoc doc) => JsonSerializer.Serialize(Named(doc), Options);

    /// <summary>A document whose placements name their recipes. Keys already in the registry are kept, so a
    /// document read and written back keeps the names an author sees.</summary>
    public static DressingDoc Named(DressingDoc doc)
    {
        var styles = new Dictionary<string, PieceRecipe>(doc.Recipes, StringComparer.Ordinal);
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, style) in styles) keys[Body(style)] = key;

        var pieces = new List<PlacedPiece>(doc.Pieces.Count);
        foreach (var piece in doc.Pieces)
        {
            var (style, kind, keyed) = RecipeOf(piece);
            if (style is null) { pieces.Add(piece); continue; }
            var body = Body(style);
            if (!keys.TryGetValue(body, out var key))
            {
                key = Unique(KeyFor(JsonNode.Parse(body) as JsonObject ?? [], kind), null, styles.Keys);
                keys[body] = key;
                styles[key] = style;
            }
            pieces.Add(keyed(key));
        }
        return Painted(doc with { Pieces = pieces, Recipes = styles });
    }

    private static DressingDoc Painted(DressingDoc doc)
    {
        var paints = new Dictionary<string, IReadOnlyList<PaintRuleJson>>(doc.Paints ?? new Dictionary<string, IReadOnlyList<PaintRuleJson>>(), StringComparer.Ordinal);
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, paint) in paints) keys.TryAdd(JsonSerializer.Serialize(paint), key);
        List<PlacedPiece> pieces = [.. doc.Pieces.Select(piece => piece is HousePiece { Paint.Count: > 0 } house ? house with { PaintKey = KeyOf(house) } : piece)];
        return doc with { Pieces = pieces, Paints = paints.Count == 0 ? null : paints };

        string KeyOf(HousePiece house)
        {
            var body = JsonSerializer.Serialize(house.Paint);
            if (keys.TryGetValue(body, out var key)) return key;
            key = FreeName.For(house.RecipeKey, paints.Keys.ToHashSet());
            (keys[body], paints[key]) = (key, house.Paint);
            return key;
        }
    }

    private static string Body(PieceRecipe style) => JsonSerializer.Serialize(style, Options);

    /// <summary>What a placement is made of, what kind of recipe that is, and how to hand it a key — the one
    /// place the three referencing kinds are listed, so a fourth is added here and nowhere else.</summary>
    private static (PieceRecipe? Style, string Kind, Func<string, PlacedPiece> Keyed) RecipeOf(PlacedPiece piece)
        => piece switch
        {
            TreePiece tree => (tree.Style, "tree", key => tree with { RecipeKey = key }),
            BoulderPiece boulder => (boulder.Style, "boulder", key => boulder with { RecipeKey = key }),
            HousePiece house => (new HouseStyleRef { Shell = house.Style }, "house", key => house with { RecipeKey = key }),
            BlocksPiece stated => (stated.Recipe, stated.Kind, key => Stated(stated, key)),
            _ => (null, "", _ => piece),
        };

    /// <summary>Every piece, parsed and upgraded; none for a document without <c>pieces</c>.</summary>
    public static DressingDoc Deserialize(string json) => Read(ParseNode(json, "the document"));

    private static DressingDoc Read(JsonNode? node)
    {
        if (node is not JsonObject root)
            throw new DressingParseException("the document", null, $"is {Describe(node)}, not an object");

        var placement = ParsePlacement(root["placement"]);
        var piecesNode = root["pieces"];
        if (piecesNode is null) return placement is null ? DressingDoc.Empty : new DressingDoc { Placement = placement };
        if (piecesNode is not JsonArray piecesArray)
            throw new DressingParseException("the document", "pieces", $"is {Describe(piecesNode)}, not a list");

        var styles = ParseRecipes(root["recipes"]);
        var paints = ParsePaints(root["paints"]);
        var pieces = new List<PlacedPiece>(piecesArray.Count);
        for (var index = 0; index < piecesArray.Count; index++)
            pieces.Add(Resolved(ParsePiece(piecesArray[index], Label(piecesArray[index], index)),
                               styles, paints, Label(piecesArray[index], index)));
        return new DressingDoc { Pieces = pieces, Recipes = styles, Paints = paints, Placement = placement };
    }

    private static IReadOnlyList<PlacementRuleJson>? ParsePlacement(JsonNode? node)
    {
        if (node is null) return null;
        if (node is not JsonArray lines)
            throw new DressingParseException("the document", "placement", $"is {Describe(node)}, not a list of lines");
        var read = new List<PlacementRuleJson>(lines.Count);
        for (var index = 0; index < lines.Count; index++)
            try { read.Add(lines[index]?.Deserialize<PlacementRuleJson>(Options) ?? throw new JsonException("a line is null")); }
            catch (JsonException ex) { throw Fault($"placement[{index}]", ex); }
        return read.Count == 0 ? null : read;
    }

    private static Dictionary<string, IReadOnlyList<PaintRuleJson>>? ParsePaints(JsonNode? node)
    {
        if (node is null) return null;
        if (node is not JsonObject entries)
            throw new DressingParseException("the document", "paints", $"is {Describe(node)}, not a table of paints");
        var paints = new Dictionary<string, IReadOnlyList<PaintRuleJson>>(StringComparer.Ordinal);
        foreach (var (key, rules) in entries)
            try { paints[key] = rules.Deserialize<List<PaintRuleJson>>() ?? throw new JsonException("is null"); }
            catch (JsonException fault) { throw Fault($"paint '{key}'", fault); }
        return paints;
    }

    /// <summary>The document's recipe registry. Absent is a document whose placements name nothing, which is
    /// every document written before recipes were named and every one carrying only drawn pieces.</summary>
    private static Dictionary<string, PieceRecipe> ParseRecipes(JsonNode? node)
    {
        if (node is null) return [];
        if (node is not JsonObject entries)
            throw new DressingParseException("the document", "recipes", $"is {Describe(node)}, not a table of recipes");

        var styles = new Dictionary<string, PieceRecipe>(StringComparer.Ordinal);
        foreach (var (key, value) in entries)
        {
            // A house recipe's shell is a style snapshot, and a part the record cannot hold — a null where it has
            // none, or a part with no courses — is refused here the way the style's own reader refuses it: read
            // past, it is a null the gate and the stamper dereference.
            if (value is JsonObject recipe && recipe["kind"] is JsonValue kind
                && kind.TryGetValue<string>(out var word) && word == "house")
            {
                if (recipe.TryGetPropertyValue("shell", out var shell) && shell is null)
                    throw new DressingParseException($"recipe '{key}'", "shell", "is stated as null");
                if (HouseStyleJson.Unreadable(shell, "shell") is { } unreadable)
                    throw new DressingParseException($"recipe '{key}'", unreadable.Field, unreadable.Detail);
            }
            if (value is JsonObject stated && stated["kind"].Word() == StatedRecipes.Kind && stated["paint"] is not null)
                throw new DressingParseException($"recipe '{key}'", "paint", "is stated on a recipe, and a stated house keeps its blocks");
            if (value is JsonObject tree && tree["kind"].Word() == PieceKinds.Tree && BlockListOf(tree) is { } field)
                throw new DressingParseException($"recipe '{key}'", field,
                    $"states a tree block by block, and one is stated with the kind {StatedRecipes.Kind} and parts");
            try
            {
                if (value.Deserialize<PieceRecipe>(Options) is { } style) styles[key] = style;
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                throw Fault($"recipe '{key}'", ex);
            }
            if (styles.GetValueOrDefault(key) is BlocksRecipe recipeRead) Check(recipeRead, $"recipe '{key}'");
            if (styles.GetValueOrDefault(key) is BoulderStyle { Rough: { } rough } && BoulderRoughFields.Check(rough, $"recipe '{key}'") is [var fault, ..])
                throw new DressingParseException(fault);
        }
        return styles;
    }

    private static string? BlockListOf(JsonObject tree) =>
        tree["form"].Word() is { } form && !form.Equals(TreeForms.Template, StringComparison.OrdinalIgnoreCase) ? "form" : tree["body"] is not null ? "body" : null;

    private static void Check(BlocksRecipe recipe, string subject)
    {
        for (var index = 0; index < recipe.Parts.Count; index++)
            if (recipe.Parts[index] is not { Name.Length: > 0, Blocks: not null })
                throw new DressingParseException(subject, $"parts[{index}]", "states no name or no blocks");
        if (recipe.Parts.CountBy(part => part.Name).FirstOrDefault(part => part.Value > 1).Key is { } name)
            throw new DressingParseException(subject, "parts", $"states the part '{name}' twice");
        if (recipe.Twice() is { } twice)
            throw new DressingParseException(subject, "parts", $"states the block at {twice} twice");
    }

    /// <summary>A placement carrying the recipe its key names. A key that names nothing is a refusal rather
    /// than a default: a tree built as a stock oak because its recipe was dropped is a map that differs from
    /// the one an author drew, and nothing downstream could tell.</summary>
    private static PlacedPiece Resolved(
        PlacedPiece piece, Dictionary<string, PieceRecipe> styles, IReadOnlyDictionary<string, IReadOnlyList<PaintRuleJson>>? paints, string subject)
    {
        var built = AsBuilt(piece, styles, subject);
        return built switch
        {
            IPointPlacement { Turn: var turn } when !IPointPlacement.Turns.Contains(turn) => throw Unturnable(subject, turn),
            IPointPlacement { Height: Height.Area { Difference: not 0 } over } and not BlocksPiece =>
                throw new DressingParseException(subject, "height", $"is {over.Difference} over the ground, and only 0 is built"),
            IPointPlacement { Height: Height.Local } => throw new DressingParseException(subject, "height", "follows each column, and only a height over the ground or a course is built"),
            CloudPiece { Course: null } => throw new DressingParseException(subject, "height", "states no course for the cloud to float at"),
            CloudPiece or BlocksPiece when ((IPointPlacement)built).Course is < 1 or >= Minecraft.Anvil.VoxelWorld.MaxHeight =>
                throw new DressingParseException(subject, "height", $"is y{((IPointPlacement)built).Course}, not between y1 and y{Minecraft.Anvil.VoxelWorld.MaxHeight - 1}"),
            TreePiece or BoulderPiece when ((IPointPlacement)built).Course is { } course =>
                throw new DressingParseException(subject, "height", $"is y{course}, and a {PlacedPiece.PieceOf(built)} is built on the ground only"),
            TreePiece tree => tree with { Style = Recipe<TreeStyle>(styles, tree.RecipeKey, subject) },
            BoulderPiece boulder => boulder with { Style = Recipe<BoulderStyle>(styles, boulder.RecipeKey, subject) },
            HousePiece house => house with { Style = Recipe<HouseStyleRef>(styles, house.RecipeKey, subject).Shell, Paint = PaintNamed(paints, house.PaintKey, subject) },
            BlocksPiece stated => ForARoom(stated with { Recipe = Recipe<BlocksRecipe>(styles, stated.RecipeKey, subject) }, subject),
            ChestPiece chest => Checked(chest, subject),
            FluidPiece { Shape: FluidShape.Basin, Level: null } => throw new DressingParseException(subject, "level", "is not stated"),
            FluidPiece when PieceOutlineFields.Fault(built, subject) is { } fault => throw new DressingParseException(fault),
            _ => built,
        };
    }

    /// <summary>A piece that states a recipe of blocks as the one piece that is built from it.</summary>
    private static PlacedPiece AsBuilt(PlacedPiece piece, Dictionary<string, PieceRecipe> recipes, string subject)
    {
        bool OfBlocks(string key) => recipes.GetValueOrDefault(key) is BlocksRecipe;
        return piece switch
        {
            ObjectPiece stated => new BlocksPiece
            {
                Kind = stated is BridgePiece ? StatedRecipes.Bridge : PieceKinds.Object, Id = stated.Id, Layer = stated.Layer, Seed = stated.Seed,
                X = stated.X, Z = stated.Z, Turn = stated.Turn, Height = stated.Height, RecipeKey = stated.RecipeKey, Mirrors = stated.Mirrors, Room = stated.Room,
            },
            TreePiece tree when OfBlocks(tree.RecipeKey) => new BlocksPiece
            {
                Kind = PieceKinds.Tree, Id = tree.Id, Layer = tree.Layer, Seed = tree.Seed,
                X = tree.X, Z = tree.Z, Turn = tree.Turn, Height = tree.Height, RecipeKey = tree.RecipeKey, Mirrors = tree.Mirrors, Room = tree.Room,
            },
            BoulderPiece boulder when OfBlocks(boulder.RecipeKey) => new BlocksPiece
            {
                Kind = PieceKinds.Boulder, Id = boulder.Id, Layer = boulder.Layer, Seed = boulder.Seed,
                X = boulder.X, Z = boulder.Z, Turn = boulder.Turn, Height = boulder.Height, RecipeKey = boulder.RecipeKey, Mirrors = boulder.Mirrors, Room = boulder.Room,
            },
            HousePiece house when OfBlocks(house.RecipeKey) => HouseOfBlocks(house, subject),
            TreePiece { Mirrors: not null } or BoulderPiece { Mirrors: not null } or HousePiece { Mirrors: not null } =>
                throw new DressingParseException(subject, "mirrors", "is read only for a piece built of a recipe of blocks"),
            TreePiece { Room: not null } or BoulderPiece { Room: not null } or HousePiece { Room: not null } =>
                throw new DressingParseException(subject, "room", "is read only for a house built of a recipe of blocks"),
            HousePiece drawn when drawn is { X: not null } or { Z: not null } or { Height: not null } or { Turn: not 0 } =>
                throw new DressingParseException(subject, "wings", "are drawn, and the house states no `x`, `z`, `turn` or `height`"),
            _ => piece,
        };
    }

    private static BlocksPiece HouseOfBlocks(HousePiece house, string subject)
    {
        if (house.Wings.Count > 0 || house.Front is not null || house.PaintKey is not null)
            throw new DressingParseException(subject, "wings", "are stated, and a house built of blocks states no `wings`, `front` or `paint`");
        if (house is not { X: { } x, Z: { } z })
            throw new DressingParseException(subject, "x", "and `z` are not both stated, and a house built of blocks stands at them");
        return new BlocksPiece
        {
            Kind = PieceKinds.House, Id = house.Id, Layer = house.Layer, Seed = house.Seed, X = x, Z = z, Turn = house.Turn, Height = house.Height,
            RecipeKey = house.RecipeKey, Mirrors = house.Mirrors, Room = house.Room,
        };
    }

    /// <summary>A piece of blocks as its document states it, under <paramref name="key"/>.</summary>
    private static PlacedPiece Stated(BlocksPiece piece, string key) => piece.Kind switch
    {
        PieceKinds.Tree => new TreePiece { Id = piece.Id, Layer = piece.Layer, Seed = piece.Seed, X = piece.X, Z = piece.Z, Turn = piece.Turn, Height = piece.Height, RecipeKey = key, Mirrors = piece.Mirrors, Room = piece.Room },
        PieceKinds.Boulder => new BoulderPiece { Id = piece.Id, Layer = piece.Layer, Seed = piece.Seed, X = piece.X, Z = piece.Z, Turn = piece.Turn, Height = piece.Height, RecipeKey = key, Mirrors = piece.Mirrors, Room = piece.Room },
        PieceKinds.House => new HousePiece { Id = piece.Id, Layer = piece.Layer, Seed = piece.Seed, X = piece.X, Z = piece.Z, Turn = piece.Turn, Height = piece.Height, RecipeKey = key, Mirrors = piece.Mirrors, Room = piece.Room },
        StatedRecipes.Bridge => new BridgePiece { Id = piece.Id, Layer = piece.Layer, Seed = piece.Seed, X = piece.X, Z = piece.Z, Turn = piece.Turn, Height = piece.Height, RecipeKey = key, Mirrors = piece.Mirrors, Room = piece.Room },
        _ => new ObjectPiece { Id = piece.Id, Layer = piece.Layer, Seed = piece.Seed, X = piece.X, Z = piece.Z, Turn = piece.Turn, Height = piece.Height, RecipeKey = key, Mirrors = piece.Mirrors, Room = piece.Room },
    };

    private static IReadOnlyList<PaintRuleJson> PaintNamed(IReadOnlyDictionary<string, IReadOnlyList<PaintRuleJson>>? paints, string? key, string subject) =>
        string.IsNullOrEmpty(key) ? []
        : paints?.GetValueOrDefault(key) ?? throw new DressingParseException(subject, "paint", $"names paint '{key}', which the document does not state");

    private static BlocksPiece ForARoom(BlocksPiece stated, string subject) => stated is not { Room: { } room, Kind: not PieceKinds.House } ? stated
        : throw new DressingParseException(subject, "room", $"names '{room}', and it is of the kind '{stated.Kind}', not '{PieceKinds.House}'");

    private static DressingParseException Unturnable(string subject, int turn) =>
        new(subject, "turn", $"is {turn}, not one of {string.Join(", ", IPointPlacement.Turns)}");

    private static ChestPiece Checked(ChestPiece chest, string subject)
    {
        if (chest.Course is { } y && (y < 1 || y >= Minecraft.Anvil.VoxelWorld.MaxHeight - 1))
            throw new DressingParseException(subject, "height", $"is y{y}, not between y1 and y{Minecraft.Anvil.VoxelWorld.MaxHeight - 2}");
        CheckedItems(chest.Items, subject);
        return chest;
    }

    /// <summary>A chest's stacks read from <paramref name="json"/>, refused for <paramref name="subject"/> where no chest holds them.</summary>
    public static IReadOnlyList<ChestItem> ParseItems(string json, string subject)
    {
        IReadOnlyList<ChestItem>? items;
        try { items = JsonSerializer.Deserialize<IReadOnlyList<ChestItem>>(json, Options); }
        catch (JsonException ex) { throw new DressingParseException(subject, "items", ex.Message); }
        return CheckedItems(items ?? throw new DressingParseException(subject, "items", "is not stated"), subject);
    }

    /// <summary>Stacks, refused for too many, a bad or doubled slot, an empty item, a bad count or enchantment.</summary>
    public static IReadOnlyList<ChestItem> CheckedItems(IReadOnlyList<ChestItem> items, string subject)
    {
        if (items.Count > ChestItem.Slots)
            throw new DressingParseException(subject, "items",
                $"holds {items.Count} stacks, more than {ChestItem.Slots}");
        var slots = new HashSet<int>();
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var field = $"items[{index}]";
            if (item.Item.Trim().Length == 0)
                throw new DressingParseException(subject, $"{field}.item", "names no item");
            if (item.Count is < 1 or > 64)
                throw new DressingParseException(subject, $"{field}.count", $"is {item.Count}, not between 1 and 64");
            if (item.Slot is { } slot && (slot < 0 || slot >= ChestItem.Slots))
                throw new DressingParseException(subject, $"{field}.slot", $"is {slot}, not between 0 and {ChestItem.Slots - 1}");
            if (item.Slot is { } stated && !slots.Add(stated))
                throw new DressingParseException(subject, $"{field}.slot", $"is {stated}, the same slot as another stack");
            for (var at = 0; at < item.Enchantments.Count; at++)
            {
                var enchantment = item.Enchantments[at];
                if (Enchantments.IdOf(enchantment.Name) is null)
                    throw new DressingParseException(subject, $"{field}.enchantments[{at}].name",
                        $"names enchantment '{enchantment.Name}', which does not exist");
                if (enchantment.Level < 1)
                    throw new DressingParseException(subject, $"{field}.enchantments[{at}].level", $"is {enchantment.Level}, less than 1");
            }
        }
        return items;
    }

    private static TStyle Recipe<TStyle>(
        Dictionary<string, PieceRecipe> styles, string key, string subject) where TStyle : PieceRecipe, new()
    {
        if (key.Length == 0) return new TStyle();
        if (!styles.TryGetValue(key, out var style))
            throw new DressingParseException(subject, "recipe", $"names recipe '{key}', which the document does not state");
        if (style is not TStyle typed)
            throw new DressingParseException(subject, "recipe", $"names recipe '{key}', which is a {StyleWord(style)} recipe");
        return typed;
    }

    private static string StyleWord(PieceRecipe style) => style switch
    {
        TreeStyle => "tree", BoulderStyle => "boulder", HouseStyleRef => "house",
        BlocksRecipe => "blocks", _ => "different",
    };

    public static string SerializePiece(PlacedPiece piece) => JsonSerializer.Serialize(piece is BlocksPiece built ? Stated(built, built.RecipeKey) : piece, Options);

    /// <summary>One recipe as a document states it — what a library row is pulled into a map's registry as.</summary>
    public static string SerializeStyle(PieceRecipe style) => JsonSerializer.Serialize(style, Options);

    /// <summary>A chest's stacks as the JSON a chest states its items in.</summary>
    public static string SerializeItems(IReadOnlyList<ChestItem> items) => JsonSerializer.Serialize(items, Options);

    /// <summary>One piece with the recipe its <c>style</c> names; throws <see cref="DressingParseException"/> naming what did not parse.</summary>
    public static PlacedPiece DeserializePiece(string json, DressingDoc? doc = null)
    {
        var node = ParseNode(json, "the piece");
        var subject = Label(node, index: null);
        return Resolved(ParsePiece(node, subject), doc?.Recipes ?? [], doc?.Paints, subject);
    }

    private static JsonNode? ParseNode(string json, string subject)
    {
        try { return Upgraded(json); }
        catch (JsonException ex) { throw Fault(subject, ex); }
    }

    private static PlacedPiece ParsePiece(JsonNode? node, string subject)
    {
        try
        {
            return JsonSerializer.Deserialize<PlacedPiece>(node, Options)
                ?? throw new DressingParseException(subject, null, "is null");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            throw Fault(subject, ex);
        }
    }

    /// <summary>Names a piece for a refusal: by its own id when it has one, otherwise by its position in the
    /// list — a piece that fails to parse may not have gotten far enough to be identified any other way.</summary>
    private static string Label(JsonNode? node, int? index)
    {
        var id = node is JsonObject obj && obj["id"] is JsonValue value && value.TryGetValue<string>(out var text)
            && text.Length > 0 ? text : null;
        return (id, index) switch
        {
            ({ } named, { } at) => $"piece '{named}' (#{at})",
            ({ } named, null) => $"piece '{named}'",
            (null, { } at) => $"piece #{at}",
            (null, null) => "the piece",
        };
    }

    /// <summary>A codec fault as the field it stopped at and what is wrong there, a kind outside the ones the
    /// field takes listing them.</summary>
    private static DressingParseException Fault(string subject, Exception ex)
    {
        var (field, detail, _) = JsonFaults.Read(ex, ex.Message.Contains(nameof(TerrainMaterial)) ? MaterialKinds : PlacedKinds);
        return new DressingParseException(subject, field, detail);
    }

    private static readonly string[] PlacedKinds = KindsOf<PlacedPiece>();
    private static readonly string[] MaterialKinds = KindsOf<TerrainMaterial>();

    private static string[] KindsOf<T>() => typeof(T)
        .GetCustomAttributes(typeof(JsonDerivedTypeAttribute), inherit: false)
        .Cast<JsonDerivedTypeAttribute>()
        .Select(attribute => (string)attribute.TypeDiscriminator!)
        .ToArray();

    private static string Describe(JsonNode? node) => node switch
    {
        null => "null",
        JsonArray => "a list",
        JsonValue value when value.TryGetValue<string>(out _) => "text",
        JsonValue value when value.TryGetValue<bool>(out _) => "true or false",
        JsonValue => "a number",
        _ => "not an object",
    };

    private static JsonNode Upgraded(string json)
    {
        var node = JsonNode.Parse(json) ?? throw new JsonException("is null");
        TerrainThemeJson.Upgrade(node);
        return node;
    }

    /// <summary>A recipe's name, read off what it is: a tree by its wood and height, a boulder by its form and
    /// size, a building by its shell's own name where it has one. Readable, because a key is what an author
    /// picks a recipe by once it is in the registry.</summary>
    private static string KeyFor(JsonObject recipe, string kind)
    {
        string Text(string field, string fallback)
            => recipe[field] is JsonValue v && v.TryGetValue<string>(out var s) && s.Length > 0 ? s : fallback;
        int Number(string field, int fallback)
            => recipe[field] is JsonValue v && v.TryGetValue<double>(out var d) ? (int)Math.Round(d) : fallback;

        if (Text("kind", "") == StatedRecipes.Kind)
            return $"{kind}-{(recipe["parts"] as JsonArray ?? []).Sum(part => (part?["blocks"] as JsonArray)?.Count ?? 0)}";
        if (kind == "house")
            return recipe["shell"]?["name"] is JsonValue n && n.TryGetValue<string>(out var shell) && shell.Length > 0
                ? Slug(shell) : "building";
        if (kind == "boulder") return $"{Text("form", "round")}-{Number("size", 4)}";

        return $"{Slug(Text("species", "oak"))}-{Number("height", 12)}";
    }

    private static string Slug(string name)
        => new string([.. name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-')]).Trim('-');

    /// <summary>The name, numbered where it is taken — two recipes that read the same way are still two
    /// recipes, and the second may not quietly become the first.</summary>
    private static string Unique(string name, JsonObject? styles, IEnumerable<string> taken)
    {
        var used = new HashSet<string>(taken, StringComparer.Ordinal);
        if (styles is not null) foreach (var (key, _) in styles) used.Add(key);
        return FreeName.For(name, used);
    }

    /// <summary>Files house forms and paints into a dressing, identical entries under one key.</summary>
    /// <param name="dressing">The dressing filed into.</param>
    public sealed class Filing(JsonObject dressing)
    {
        private readonly Dictionary<string, string> forms = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> paints = new(StringComparer.Ordinal);

        /// <summary>The key of a form in <c>recipes</c>, named for the shell.</summary>
        /// <param name="shell">The fields of the form.</param>
        public string Form(JsonObject shell)
        {
            var recipe = new JsonObject { ["kind"] = PieceKinds.House, ["shell"] = shell.DeepClone() };
            return Keyed("recipes", forms, recipe, KeyFor(recipe, PieceKinds.House));
        }

        /// <summary>The key of a paint in <c>paints</c>, named for the form of the house that carries it.</summary>
        /// <param name="rules">The paint's rules.</param>
        /// <param name="form">The key of the house's form.</param>
        public string Paint(JsonArray rules, string? form)
        {
            var name = form is { Length: > 0 } ? form : "paint";
            return Keyed("paints", paints, rules.DeepClone(), name);
        }

        private string Keyed(string member, Dictionary<string, string> minted, JsonNode entry, string name)
        {
            var body = entry.ToJsonString();
            if (minted.TryGetValue(body, out var key)) return key;
            var registry = dressing[member] as JsonObject;
            if (registry is null) dressing[member] = registry = [];
            key = Unique(name, registry, minted.Values);
            registry[key] = entry;
            return minted[body] = key;
        }
    }
}
