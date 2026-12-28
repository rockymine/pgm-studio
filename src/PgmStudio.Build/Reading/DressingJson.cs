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
    /// pass runs a kind at a time and a prop meets the claims of everything placed before it, so where a prop
    /// sits in this list is part of what it is allowed to stand on.</summary>
    public List<PlacedProp> Props { get; init; } = [];

    /// <summary>The recipes this document's placements name, by key — what a tree, a boulder or a building is
    /// made of, stated once however many placements wear it. A library row is pulled in here and the key is
    /// what the placements carry (<see cref="PropStyle"/>).</summary>
    public Dictionary<string, PropStyle> Styles { get; init; } = [];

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
/// deserializes, so there is no second model of a prop to fall out of step with this one.
///
/// <para>Props are polymorphic on a <c>kind</c> discriminator (<see cref="PlacedProp"/>), which is what lets
/// one list hold a path, a tree and an area without the reader having to sort them first.</para>
///
/// <para>A document that does not parse throws <see cref="DressingParseException"/> naming the prop and the
/// field, rather than being read as though it had no props — a hand-edited or generated blob with one bad
/// field must not cost the whole map its dressing.</para>
/// </summary>
public static class DressingJson
{
    /// <summary>Canonical options: camelCase names, compact, enums by name — a form written by hand or read in
    /// a diff should say <c>"cairn"</c>, not <c>3</c>. <see cref="JsonSerializerOptions.AllowOutOfOrderMetadataProperties"/>
    /// reads a prop's or a material's <c>kind</c> wherever it falls in the object rather than only as the first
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
        var styles = new Dictionary<string, PropStyle>(doc.Styles, StringComparer.Ordinal);
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, style) in styles) keys[Body(style)] = key;

        var props = new List<PlacedProp>(doc.Props.Count);
        foreach (var prop in doc.Props)
        {
            var (style, kind, keyed) = RecipeOf(prop);
            if (style is null) { props.Add(prop); continue; }
            var body = Body(style);
            if (!keys.TryGetValue(body, out var key))
            {
                key = Unique(KeyFor(JsonNode.Parse(body) as JsonObject ?? [], kind), null, styles.Keys);
                keys[body] = key;
                styles[key] = style;
            }
            props.Add(keyed(key));
        }
        return Painted(doc with { Props = props, Styles = styles });
    }

    private static DressingDoc Painted(DressingDoc doc)
    {
        var paints = new Dictionary<string, IReadOnlyList<PaintRuleJson>>(doc.Paints ?? new Dictionary<string, IReadOnlyList<PaintRuleJson>>(), StringComparer.Ordinal);
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, paint) in paints) keys.TryAdd(JsonSerializer.Serialize(paint), key);
        List<PlacedProp> props = [.. doc.Props.Select(prop => prop is HouseProp { Paint.Count: > 0 } house ? house with { PaintKey = KeyOf(house) } : prop)];
        return doc with { Props = props, Paints = paints.Count == 0 ? null : paints };

        string KeyOf(HouseProp house)
        {
            var body = JsonSerializer.Serialize(house.Paint);
            if (keys.TryGetValue(body, out var key)) return key;
            key = FreeName.For(house.StyleKey, paints.Keys.ToHashSet());
            (keys[body], paints[key]) = (key, house.Paint);
            return key;
        }
    }

    private static string Body(PropStyle style) => JsonSerializer.Serialize(style, Options);

    /// <summary>What a placement is made of, what kind of recipe that is, and how to hand it a key — the one
    /// place the three referencing kinds are listed, so a fourth is added here and nowhere else.</summary>
    private static (PropStyle? Style, string Kind, Func<string, PlacedProp> Keyed) RecipeOf(PlacedProp prop)
        => prop switch
        {
            TreeProp tree => (tree.Style, "tree", key => tree with { StyleKey = key }),
            BoulderProp boulder => (boulder.Style, "boulder", key => boulder with { StyleKey = key }),
            HouseProp house => (new HouseStyleRef { Shell = house.Style }, "house", key => house with { StyleKey = key }),
            RecipeProp stated => (stated.Style, StatedRecipes.Kind, key => stated with { StyleKey = key }),
            _ => (null, "", _ => prop),
        };

    /// <summary>Every prop, parsed and upgraded; none for a document without <c>props</c>.</summary>
    public static DressingDoc Deserialize(string json) => Deserialize(json, out _);

    /// <summary>Every prop, parsed and upgraded, and the fields of the document that went unread.</summary>
    public static DressingDoc Deserialize(string json, out IReadOnlyList<string> unread)
    {
        var node = ParseNode(json, "the document");
        var doc = Read(node);
        unread = DocumentShape.Unread(node, doc);
        return doc;
    }

    private static DressingDoc Read(JsonNode? node)
    {
        if (node is not JsonObject root)
            throw new DressingParseException("the document", null, $"is {Describe(node)}, not an object");

        var placement = ParsePlacement(root["placement"]);
        var propsNode = root["props"];
        if (propsNode is null) return placement is null ? DressingDoc.Empty : new DressingDoc { Placement = placement };
        if (propsNode is not JsonArray propsArray)
            throw new DressingParseException("the document", "props", $"is {Describe(propsNode)}, not a list");

        var styles = ParseStyles(root["styles"]);
        var paints = ParsePaints(root["paints"]);
        var props = new List<PlacedProp>(propsArray.Count);
        for (var index = 0; index < propsArray.Count; index++)
            props.Add(Resolved(ParseProp(propsArray[index], Label(propsArray[index], index)),
                               styles, paints, Label(propsArray[index], index)));
        return new DressingDoc { Props = props, Styles = styles, Paints = paints, Placement = placement };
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
    /// every document written before recipes were named and every one carrying only drawn props.</summary>
    private static Dictionary<string, PropStyle> ParseStyles(JsonNode? node)
    {
        if (node is null) return [];
        if (node is not JsonObject entries)
            throw new DressingParseException("the document", "styles", $"is {Describe(node)}, not a table of recipes");

        var styles = new Dictionary<string, PropStyle>(StringComparer.Ordinal);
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
                    $"states a tree block by block, and one is stated with the kind {StatedRecipes.Kind}, a label and parts");
            try
            {
                if (value.Deserialize<PropStyle>(Options) is { } style) styles[key] = style;
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                throw Fault($"recipe '{key}'", ex);
            }
            if (styles.GetValueOrDefault(key) is RecipeStyle recipeRead) Check(recipeRead, $"recipe '{key}'");
            if (styles.GetValueOrDefault(key) is BoulderStyle { Rough: { } rough } && BoulderRoughFields.Check(rough, $"recipe '{key}'") is [var fault, ..])
                throw new DressingParseException(fault);
        }
        return styles;
    }

    private static string? BlockListOf(JsonObject tree) =>
        tree["form"].Word() is { } form && !form.Equals(TreeForms.Template, StringComparison.OrdinalIgnoreCase) ? "form" : tree["body"] is not null ? "body" : null;

    private static void Check(RecipeStyle recipe, string subject)
    {
        if (!StatedRecipes.Labels.Contains(recipe.Label))
            throw new DressingParseException(subject, "label", $"is '{recipe.Label}', not one of {string.Join(", ", StatedRecipes.Labels)}");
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
    private static PlacedProp Resolved(
        PlacedProp prop, Dictionary<string, PropStyle> styles, IReadOnlyDictionary<string, IReadOnlyList<PaintRuleJson>>? paints, string subject) => prop switch
    {
        IPointPlacement { Turn: var turn } when !IPointPlacement.Turns.Contains(turn) => throw Unturnable(subject, turn),
        IPointPlacement { Height: Height.Area { Difference: not 0 } over } and not RecipeProp =>
            throw new DressingParseException(subject, "height", $"is {over.Difference} over the ground, and only 0 is built"),
        IPointPlacement { Height: Height.Local } => throw new DressingParseException(subject, "height", "follows each column, and only a height over the ground or a course is built"),
        CloudProp { Course: null } => throw new DressingParseException(subject, "height", "states no course for the cloud to float at"),
        CloudProp or RecipeProp when ((IPointPlacement)prop).Course is < 1 or >= Minecraft.Anvil.VoxelWorld.MaxHeight =>
            throw new DressingParseException(subject, "height", $"is y{((IPointPlacement)prop).Course}, not between y1 and y{Minecraft.Anvil.VoxelWorld.MaxHeight - 1}"),
        TreeProp or BoulderProp when ((IPointPlacement)prop).Course is { } course =>
            throw new DressingParseException(subject, "height", $"is y{course}, and a {PlacedProp.PieceOf(prop)} is built on the ground only"),
        TreeProp tree => tree with { Style = Recipe<TreeStyle>(styles, tree.StyleKey, subject) },
        BoulderProp boulder => boulder with { Style = Recipe<BoulderStyle>(styles, boulder.StyleKey, subject) },
        HouseProp house => house with { Style = Recipe<HouseStyleRef>(styles, house.StyleKey, subject).Shell, Paint = PaintNamed(paints, house.PaintKey, subject) },
        RecipeProp stated => ForARoom(stated with { Style = Recipe<RecipeStyle>(styles, stated.StyleKey, subject) }, subject),
        ChestProp chest => Checked(chest, subject),
        FluidProp { Shape: FluidShape.Basin, Level: null } => throw new DressingParseException(subject, "level", "is not stated"),
        FluidProp when PropOutlineFields.Fault(prop, subject) is { } fault => throw new DressingParseException(fault),
        _ => prop,
    };

    private static IReadOnlyList<PaintRuleJson> PaintNamed(IReadOnlyDictionary<string, IReadOnlyList<PaintRuleJson>>? paints, string? key, string subject) =>
        string.IsNullOrEmpty(key) ? []
        : paints?.GetValueOrDefault(key) ?? throw new DressingParseException(subject, "paint", $"names paint '{key}', which the document does not state");

    private static RecipeProp ForARoom(RecipeProp stated, string subject) => stated is not { Room: { } room, Style.Label: not PieceKinds.House } ? stated
        : throw new DressingParseException(subject, "room", $"names '{room}', and its recipe is labelled '{stated.Style.Label}', not '{PieceKinds.House}'");

    private static DressingParseException Unturnable(string subject, int turn) =>
        new(subject, "turn", $"is {turn}, not one of {string.Join(", ", IPointPlacement.Turns)}");

    private static ChestProp Checked(ChestProp chest, string subject)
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
        Dictionary<string, PropStyle> styles, string key, string subject) where TStyle : PropStyle, new()
    {
        if (key.Length == 0) return new TStyle();
        if (!styles.TryGetValue(key, out var style))
            throw new DressingParseException(subject, "style", $"names recipe '{key}', which the document does not state");
        if (style is not TStyle typed)
            throw new DressingParseException(subject, "style", $"names recipe '{key}', which is a {StyleWord(style)} recipe");
        return typed;
    }

    private static string StyleWord(PropStyle style) => style switch
    {
        TreeStyle => "tree", BoulderStyle => "boulder", HouseStyleRef => "house",
        RecipeStyle => "stated", _ => "different",
    };

    public static string SerializeProp(PlacedProp prop) => JsonSerializer.Serialize(prop, Options);

    /// <summary>One recipe as a document states it — what a library row is pulled into a map's registry as.</summary>
    public static string SerializeStyle(PropStyle style) => JsonSerializer.Serialize(style, Options);

    /// <summary>A chest's stacks as the JSON a chest states its items in.</summary>
    public static string SerializeItems(IReadOnlyList<ChestItem> items) => JsonSerializer.Serialize(items, Options);

    /// <summary>One prop with the recipe its <c>style</c> names; throws <see cref="DressingParseException"/> naming what did not parse.</summary>
    public static PlacedProp DeserializeProp(string json, DressingDoc? doc = null)
    {
        var node = ParseNode(json, "the prop");
        var subject = Label(node, index: null);
        var styles = new Dictionary<string, PropStyle>(doc?.Styles ?? [], StringComparer.Ordinal);
        if (node is JsonObject bare)
            foreach (var (key, style) in ParseStyles(bare["styles"])) styles[key] = style;
        return Resolved(ParseProp(node, subject), styles, doc?.Paints, subject);
    }

    private static JsonNode? ParseNode(string json, string subject)
    {
        try { return Upgraded(json); }
        catch (JsonException ex) { throw Fault(subject, ex); }
    }

    private static PlacedProp ParseProp(JsonNode? node, string subject)
    {
        try
        {
            return JsonSerializer.Deserialize<PlacedProp>(node, Options)
                ?? throw new DressingParseException(subject, null, "is null");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            throw Fault(subject, ex);
        }
    }

    /// <summary>Names a prop for a refusal: by its own id when it has one, otherwise by its position in the
    /// list — a prop that fails to parse may not have gotten far enough to be identified any other way.</summary>
    private static string Label(JsonNode? node, int? index)
    {
        var id = node is JsonObject obj && obj["id"] is JsonValue value && value.TryGetValue<string>(out var text)
            && text.Length > 0 ? text : null;
        return (id, index) switch
        {
            ({ } named, { } at) => $"prop '{named}' (#{at})",
            ({ } named, null) => $"prop '{named}'",
            (null, { } at) => $"prop #{at}",
            (null, null) => "the prop",
        };
    }

    /// <summary>A codec fault as the field it stopped at and what is wrong there, a kind outside the ones the
    /// field takes listing them.</summary>
    private static DressingParseException Fault(string subject, Exception ex)
    {
        var (field, detail, _) = JsonFaults.Read(ex, ex.Message.Contains(nameof(TerrainMaterial)) ? MaterialKinds : PropKinds);
        return new DressingParseException(subject, field, detail);
    }

    private static readonly string[] PropKinds = KindsOf<PlacedProp>();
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

    /// <summary>
    /// Carry stored dressing forward onto the current model, in place — the sibling of
    /// <see cref="TerrainThemeJson.Upgrade"/>, and it delegates to that one for the materials a prop now holds,
    /// so a bank, a pave and a rock are all read by the same rules a theme's buckets are.
    ///
    /// <para><b>A boulder's <c>blockId</c>/<c>blockData</c> → <c>rock</c>.</b> A rock was one block and is now a
    /// material, so the stored pair becomes the solid it always was.</para>
    ///
    /// <para><b>A house's <c>points</c> → <c>wings</c>.</b> A placed building is a list of one or more touching
    /// rectangles (wings); a stored one carries two corners, so they become the single wing's own two
    /// corners, wrapped in a list of one entry.</para>
    /// </summary>
    private static JsonNode Upgraded(string json)
    {
        var node = JsonNode.Parse(json) ?? throw new JsonException("is null");
        // Either a whole document or one bare prop — both readers upgrade, since a prop is edited on its own.
        var props = node is JsonObject doc && doc["props"] is JsonArray list ? list.AsEnumerable() : [node];
        foreach (var prop in props) UpgradeProp(prop as JsonObject);
        TerrainThemeJson.Upgrade(node);
        if (node is JsonObject document)
            Registered(document);
        return node;
    }

    /// <summary>
    /// Lift every placement's inline recipe into the document's registry, under a key one recipe owns.
    ///
    /// <para>A stored placement states what it is made of on itself, because it was written before a recipe had
    /// a name. Reading it forward names it: identical recipes collapse onto one key, so a board's hundreds of
    /// trees arrive as the few dozen recipes they always were, and the placement is left carrying the key. A
    /// document that already names its recipes has nothing inline to lift and passes through.</para>
    ///
    /// <para>The key is minted from the recipe rather than counted, so re-reading one document twice mints the
    /// same names and a diff between two saves shows what changed rather than a renumbering.</para>
    /// </summary>
    private static void Registered(JsonObject document)
    {
        // A document's list, or the one prop this is: an edited prop arrives on its own and states its recipe
        // inline exactly as a stored placement does.
        var props = document["props"] as JsonArray ?? (document["kind"] is not null ? [document] : null);
        if (props is null) return;
        var styles = document["styles"] as JsonObject;
        var minted = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var node in props)
        {
            if (node is not JsonObject prop) continue;
            var kind = prop["kind"] is JsonValue k && k.TryGetValue<string>(out var name) ? name : null;
            if (kind is not ("tree" or "boulder" or "house" or StatedRecipes.Kind)) continue;
            // A prop already naming its recipe is one this has read before: the key is a string where an
            // unlifted recipe is an object (a house's shell) or a spread of fields (a tree's, a boulder's).
            if (prop["style"] is JsonValue) continue;
            if (kind != "house" && prop["style"] is JsonObject)
                throw new DressingParseException(Label(prop, props.IndexOf(prop)), "style",
                    "is an object, not the name of a recipe in `styles`");

            var recipe = Lifted(prop, kind);
            if (recipe is null) continue;
            var body = recipe.ToJsonString();
            if (!minted.TryGetValue(body, out var key))
            {
                key = Unique(KeyFor(recipe, kind), styles, minted.Values);
                minted[body] = key;
                styles ??= [];
                styles[key] = recipe;
            }
            prop["style"] = key;
        }

        if (styles is not null) document["styles"] = styles;
        PaintsLifted(document, props);
    }

    private static void PaintsLifted(JsonObject document, JsonArray props)
    {
        var paints = document["paints"] as JsonObject;
        var minted = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var house in props.OfType<JsonObject>().Where(prop => prop["paint"] is JsonArray))
        {
            var paint = house["paint"]!.DeepClone();
            if (!minted.TryGetValue(paint.ToJsonString(), out var key))
            {
                key = Unique(house["style"].Word() is { Length: > 0 } style ? style : "paint", paints, minted.Values);
                (minted[paint.ToJsonString()], paints) = (key, paints ?? []);
                paints[key] = paint;
            }
            house["paint"] = key;
        }
        if (paints is not null) document["paints"] = paints;
    }

    /// <summary>One placement's inline recipe, taken off it — the fields that say what it is made of, leaving
    /// the ones that say where it stands.</summary>
    private static JsonObject? Lifted(JsonObject prop, string kind)
    {
        if (kind == "house")
            return prop["style"] is JsonObject shell
                ? new JsonObject { ["kind"] = "house", ["shell"] = shell.DeepClone() }
                : new JsonObject { ["kind"] = "house", ["shell"] = new JsonObject() };

        string[] fields = kind switch
        {
            "tree" => ["form", "species", "wood", "height", "stems", "leader", "flow", "branchAngle", "levels", "whorled",
                       "leafSize", "body", "cut", "builder"],
            StatedRecipes.Kind => ["label", "parts", "cut", "builder"],
            _ => ["form", "size", "rock"],
        };

        var recipe = new JsonObject { ["kind"] = kind };
        foreach (var field in fields)
            if (prop[field] is { } value) { recipe[field] = value.DeepClone(); prop.Remove(field); }
        return recipe;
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

        if (kind == "house")
            return recipe["shell"]?["name"] is JsonValue n && n.TryGetValue<string>(out var shell) && shell.Length > 0
                ? Slug(shell) : "building";
        if (kind == "boulder") return $"{Text("form", "round")}-{Number("size", 4)}";

        if (kind == StatedRecipes.Kind)
            return $"{Text("label", PieceKinds.Object)}-{(recipe["parts"] as JsonArray ?? []).Sum(part => (part?["blocks"] as JsonArray)?.Count ?? 0)}";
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

    private static void UpgradeProp(JsonObject? prop)
    {
        if (prop is null) return;
        var kind = prop["kind"] is JsonValue k && k.TryGetValue<string>(out var name) ? name : null;

        if (kind == "boulder" && prop["rock"] is null && prop["blockId"] is JsonValue id)
        {
            prop["rock"] = Solid(id, prop["blockData"]);
            prop.Remove("blockId");
            prop.Remove("blockData");
        }

        if (kind == "house" && prop["wings"] is null && prop["points"] is JsonArray points)
        {
            prop["wings"] = new JsonArray(points.DeepClone());
            prop.Remove("points");
        }

        // A wing is a rectangle plus what it states about itself, so a stored corner pair on its own
        // becomes an entry that states nothing and therefore wears the building's
        // own everything, which is exactly what a bare corner pair means.
        if (kind == "house" && prop["wings"] is JsonArray wings)
            for (var index = 0; index < wings.Count; index++)
                if (wings[index] is JsonArray corners)
                    wings[index] = new JsonObject { ["corners"] = corners.DeepClone() };
    }

    private static JsonObject Solid(JsonNode? id, JsonNode? data) => new()
    {
        ["kind"] = "solid",
        ["id"] = id?.DeepClone() ?? 1,
        ["data"] = data?.DeepClone() ?? 0,
    };
}
