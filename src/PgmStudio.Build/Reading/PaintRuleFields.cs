using PgmStudio.Build.Masks;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The paint of a layout with the ids of the map's places.</summary>
/// <param name="Layout">The layout that states the paint rules.</param>
/// <param name="Places">The ids the places document states.</param>
public sealed record PlacedPaint(SketchLayout Layout, IReadOnlyCollection<string> Places);

/// <summary>One mask of a list, with where it stands and what it belongs to.</summary>
internal sealed record StatedMask(MaskJson Mask, string Where, string Named, IReadOnlyList<string> Subjects)
{
    /// <summary>The ids of the rules before its own that lay into the air, none where its own does not.</summary>
    public IReadOnlyCollection<string> Grown { get; init; } = [];

    /// <summary>Whether its own rule lays into the air.</summary>
    public bool Grows { get; init; }
}

/// <summary>What a paint rule may paint by a name: one placed piece by its id, or every one of a kind.</summary>
/// <param name="Kind">What it is called: house, tree, boulder, cloud or object.</param>
/// <param name="Parts">The parts a mask may name on it.</param>
internal sealed record PaintedPiece(string Kind, IReadOnlyList<string> Parts);

/// <summary>The checked fields of the paint rules of a layout.</summary>
public static class PaintRuleFields
{
    private const string Layout = "layout";
    private const string Masks = "paint[].masks[]";
    private const int FarthestAcross = 8, FarthestOver = 16, FarthestUpright = 16;

    private static readonly string[] Span = ["from", "to"];

    private static readonly string[] Walls = [StampParts.Wall, StampParts.Head, StampParts.Post, StampParts.Bay, StampParts.Beam, StampParts.Gable];

    private static readonly IReadOnlyDictionary<string, string[]> PartsOf = new Dictionary<string, string[]>
    {
        [PieceKinds.House] = StampParts.OfHouse,
        [PieceKinds.Tree] = [StampParts.Foot, StampParts.Trunk, StampParts.Crown],
        [PieceKinds.Boulder] = [StampParts.Foot, StampParts.Bed, StampParts.Rock],
        [PieceKinds.Cloud] = [StampParts.Lobe],
        [PieceKinds.Object] = [],
    };

    private static readonly IReadOnlyDictionary<string, string[]> ByKind = new Dictionary<string, string[]>
    {
        [MaskKinds.Depth] = Span,
        [MaskKinds.Height] = Span,
        [MaskKinds.Slope] = Span,
        [MaskKinds.Blocks] = ["blocks", "groups", "of", "parts", "side", "within", "not"],
        [MaskKinds.Cell] = [.. Span, "seed", "cellSize", "jitter", "warp", "rise"],
        [MaskKinds.Voronoi] = [.. Span, "seed", "cellSize", "rise"],
        [MaskKinds.Noise] = [.. Span, "seed", "scale", "octaves", "rise"],
        [MaskKinds.Turbulence] = [.. Span, "seed", "scale", "octaves", "rise"],
        [MaskKinds.Electric] = [.. Span, "seed", "scale", "octaves", "rise"],
        [MaskKinds.Checker] = [.. Span, "cellSize"],
        [MaskKinds.Stripes] = [.. Span, "cellSize", "angle"],
    };

    private static readonly IReadOnlyDictionary<string, PropertyInfo> OfOutline = typeof(StatedOutline).GetProperties()
        .Where(property => property.Name != nameof(StatedOutline.Type) && property.GetCustomAttribute<JsonPropertyNameAttribute>() is not null)
        .ToDictionary(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);

    private static readonly IReadOnlyDictionary<string, PropertyInfo> Own = typeof(MaskJson).GetProperties()
        .Where(property => property.Name != nameof(MaskJson.Kind))
        .ToDictionary(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name);

    /// <summary>The fields a mask of a kind reads, beside the kind itself.</summary>
    public static IReadOnlyList<string> ReadBy(string kind) => ByKind[kind];

    /// <summary>The fields a layout answers for without its places.</summary>
    internal static IReadOnlyList<FieldRow<SketchLayout>> Rows { get; } =
    [
        .. OutlineFields.Rows<SketchLayout>(
            new OutlineUse(Layout, "paint[].outline", OutlineKinds.Painted, SketchRules.NamesNothing, SketchRules.DrawsNothing, Severity.Complaint, [OutlineKinds.Polygon],
                [.. OutlineReader.LineEndsNamed.Keys], [OutlineKinds.Polyline]),
            layout => Rules(layout).Where(entry => entry.Rule.Outline is { Of: null or "" })
                .Select(entry => new OutlineAt(entry.Rule.Outline!, $"paint[{entry.At}].outline", $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]))),
        new FieldRow<SketchLayout, string?>(Layout, "paint[].outline", "field", RequestRules.Unread, Severity.Complaint, new WordOf(["of"]),
            layout => Rules(layout).Where(entry => entry.Rule.Outline is { Of.Length: > 0 }).SelectMany(entry => Drawn(entry.Rule.Outline!)
                .Select(field => new FieldPlace<string?>($"paint[{entry.At}].outline.{field}", field, $"the outline of paint rule '{entry.Rule.Id}'", [entry.Rule.Id])))),
        Said("label", RequestRules.Unreadable, Severity.Refusal, new WordOf(PaintLabels.All), rule => rule.Label),
        Said("material", RequestRules.Unreadable, Severity.Refusal, new TextThat("a `material`, a `biome` or a `recipe`: a rule that states none does nothing", _ => false),
            rule => rule is { Off: false, Material: null, Biome: null, Recipe: null } ? "none" : null),
        Said("recipe", RequestRules.Unreadable, Severity.Refusal, new TextThat("a recipe with `parts` of `blocks`, each `[x, y, z, id, data]` and none of them air", _ => false),
            rule => rule.Recipe is not null && PaintRuleReader.PatternOf(rule) is null ? "recipe" : null),
        Said("recipe", RequestRules.Unreadable, Severity.Refusal, new TextThat("left out of a rule with a `material`: a rule lays one of the two", _ => false),
            rule => rule is { Material: not null, Recipe: not null } ? "recipe" : null),
        Said("recipe", RequestRules.Unreadable, Severity.Refusal, new TextThat("left out: a hall or a piece painted by its id takes no block list, so name its ground with an `outline`", _ => false),
            rule => rule.Recipe is null ? null : "recipe", layout => Pieces(layout).Keys.Union(Halls(layout)).ToHashSet()),
        Said("every", RequestRules.Unreadable, Severity.Refusal, new TextThat("at least as many blocks as the recipe is wide", _ => false),
            rule => rule.Every is { } every && PaintRuleReader.PatternOf(rule) is { } pattern && every < pattern.Width ? $"{every}" : null),
        Said("every", RequestRules.Unread, Severity.Complaint, new TextThat("left out of a rule without a `recipe`", _ => false),
            rule => rule is { Recipe: null, Every: { } every } ? $"{every}" : null),
        Said("cut", RequestRules.Unread, Severity.Complaint, new TextThat("left out of a rule without a `recipe`", _ => false),
            rule => rule is { Recipe: null, Cut: true } ? "true" : null),
        Said("biome", RequestRules.Unread, Severity.Complaint, new TextThat("left out: a hall or a piece painted by its id takes no biome of its own, so name its ground with an `outline`", _ => false),
            rule => rule.Biome is null ? null : "biome", layout => Pieces(layout).Keys.Union(Halls(layout)).ToHashSet()),
        Said("label", RequestRules.Unread, Severity.Complaint, new TextThat("a rule with a `material`: a rule that only states a biome lays no ground to use", _ => false),
            rule => rule is { Material: null, Biome: not null } ? rule.Label : null),
        Said("countsFrom", RequestRules.Unreadable, Severity.Refusal, new WordOf(CountsFrom.All), rule => rule.CountsFrom),
        Said("countsFrom", RequestRules.Unread, Severity.Complaint, new TextThat("left out: a hall or a piece painted by its id is no shape, so it counts as it is drawn", _ => false),
            rule => rule.CountsFrom, layout => Pieces(layout).Keys.Union(Halls(layout)).ToHashSet()),
        .. MaskRows(Masks, Of, standing: false),
        .. OfGrowingRules(),
        .. OfHouseRules(),
    ];

    /// <summary>The fields of a list of masks, each held where <paramref name="of"/> finds it.</summary>
    /// <param name="path">The path of the masks in the layout.</param>
    /// <param name="of">How a mask is found.</param>
    /// <param name="standing">Whether the masks are asked where a thing stands.</param>
    internal static IEnumerable<FieldRow<SketchLayout>> MaskRows(string path, Func<SketchLayout, IEnumerable<StatedMask>> of, bool standing)
    {
        IEnumerable<StatedMask> OfTheGround(SketchLayout layout) => of(layout).Where(entry => entry.Mask.Of is not { } id || !entry.Grown.Contains(id));
        return
        [
            WordAt(path, of, "kind", "kind", MaskKinds.All, mask => mask.Kind, mustState: true),
            .. ByKind.GroupBy(kind => string.Join(' ', kind.Value), kind => kind.Key).Select(kinds => new FieldRow<SketchLayout, string?>(Layout, path, "field", RequestRules.Unread, Severity.Complaint,
                new WordOf(ByKind[kinds.First()]), layout => of(layout).Where(entry => kinds.Contains(entry.Mask.Kind)).SelectMany(entry => Own.Where(field => field.Value.GetValue(entry.Mask) is not (null or false))
                    .Select(field => new FieldPlace<string?>($"{entry.Where}.{field.Key}", field.Key, $"the {entry.Mask.Kind} mask of {entry.Named}", entry.Subjects))))),
            WordAt(path, of, "side", "side", MaskSides.All, mask => mask.Side),
            NamesAt(path, of, "parts", "part", RequestRules.Unreadable, new WordOf(StampParts.OfHouse),
                (layout, mask) => mask.Of is { } id && Houses(layout).Contains(id) && !Recipes(layout).Contains(id) ? Named(mask) : []),
            NamesAt(path, of, "parts", "part", RequestRules.Unreadable, new TextThat("a part the house's recipe states", _ => false),
                (layout, mask) => mask.Of is { } id && Houses(layout).Contains(id) && Recipes(layout).Contains(id) ? Named(mask).Except(Pieces(layout)[id].Parts) : []),
            NamesAt(path, of, "parts", "part", RequestRules.Unreadable, new WordOf(Enclosure.PaintedParts),
                (layout, mask) => mask.Of is { } id && Halls(layout).Contains(id) ? Named(mask) : []),
            .. standing
                ? (FieldRow<SketchLayout>[])[NamesAt(path, of, "parts", "part", RequestRules.Unreadable, new TextThat("left out: only a house or a hall has parts", _ => false),
                    (layout, mask) => mask.Parts is not null && (mask.Of is not { } id || !Houses(layout).Contains(id) && !Halls(layout).Contains(id)) ? ["parts"] : [])]
                : PartsOfPaint(path, of),
            NamesAt(path, of, "parts", "part", RequestRules.Unreadable, new TextThat("at least one part, or left out for all of it", _ => false),
                (_, mask) => mask.Parts is { Count: 0 } ? ["[]"] : []),
            NamesAt(path, of, "blocks", "block", SketchRules.NamesNothing, new TextThat("a block name of GET /api/blocks", name => MaskReader.BlocksNamed(name).Count > 0),
                (_, mask) => mask.Blocks ?? []),
            NamesAt(path, of, "groups", "block group", SketchRules.NamesNothing, new WordOf([.. BlockGroups.All.Select(group => group.Name)]), (_, mask) => mask.Groups ?? []),
            NamesAt(path, of, "of", "word", SketchRules.NamesNothing, new TextThat("a place read `across`, as `side: across`", _ => false),
                (_, mask) => mask.Of is { } word && mask.Side != MaskSides.Across && word != PlayRegions.Goal && PieceKinds.PaintedPlace(word) ? [word] : []),
            NamesAt(path, of, "of", "word", SketchRules.NamesNothing, new TextThat(standing ? "a piece or a kind: only a paint rule looks for the void"
                    : "the void with `side: beside` or a compass side and no blocks, groups or parts: it is a column that holds no block", _ => false),
                (_, mask) => mask.Of == PieceKinds.Void && (standing || !(mask.Side == MaskSides.Beside || MaskSides.Compass.Contains(mask.Side))
                    || mask is not { Blocks: null or { Count: 0 }, Groups: null or { Count: 0 }, Parts: null }) ? [mask.Of] : []),
            .. standing
                ? (FieldRow<SketchLayout>[])[NamesAt(path, of, "side", "side", RequestRules.Unreadable, new TextThat("another side: a compass side turns with each copy of a painted block, and where a thing stands nothing turns", _ => false),
                    (_, mask) => MaskSides.Compass.Contains(mask.Side) ? [mask.Side] : []),
                    NamesAt(path, of, "of", "id", SketchRules.NamesNothing, new StatedId(),
                    (layout, mask) => mask.Of is { } id && !PieceKinds.Listed(id) && id != PieceKinds.OtherPieces ? [id] : [], StandingIds),
                    NamesAt(path, of, "side", "side", RequestRules.Unreadable, new TextThat("left out: a painted ground owns no block to look across at", _ => false),
                        (layout, mask) => mask.Side == MaskSides.Across && mask.Of is { } id && PaintRuleIds(layout).Contains(id) ? [mask.Side] : [])]
                :
                [
                    NamesAt(path, OfTheGround, "of", "id", SketchRules.NamesNothing, new TextThat("a ground shape, a modifier, a fluid, a house, a tree, a boulder, a cloud or a recipe: no rule paints this or looks for it", _ => false),
                        (layout, mask) => mask.Of is { } id && !IsWord(mask) && Later(layout).Contains(id) && !Pieces(layout).ContainsKey(id) ? [id] : []),
                    NamesAt(path, of, "of", "word", SketchRules.NamesNothing, new WordOf([.. PieceKinds.Painted, .. PieceKinds.OwnPlace]),
                        (_, mask) => IsWord(mask) && !PieceKinds.PaintedPlace(mask.Of!) ? [mask.Of] : []),
                    NamesAt(path, of, "of", "word", SketchRules.NamesNothing, new TextThat("one hall by its id: a rule with no `side` paints the hall it names", _ => false),
                        (_, mask) => mask is { Of: PieceKinds.Enclosure, Side: null or MaskSides.At } ? [mask.Of] : []),
                    NamesAt(path, layout => OfTheGround(layout).Where(entry => !entry.Grows), "of", "id", SketchRules.NamesNothing, new StatedId(),
                        (layout, mask) => mask.Of is { } id && !IsWord(mask) && !Later(layout).Contains(id) ? [id] : [], layout => Sought(layout).ToHashSet(StringComparer.Ordinal)),
                    NamesAt(path, layout => OfTheGround(layout).Where(entry => entry.Grows), "of", "id or rule", SketchRules.NamesNothing, new StatedId(),
                        (layout, mask) => mask.Of is { } id && !IsWord(mask) && !Later(layout).Contains(id) ? [id] : [], layout => [.. Sought(layout), .. Growing(layout).Select(rule => rule.Rule.Id)]),
                    NamesAt(path, of, "of", "id", SketchRules.NamesNothing, new OwnId(), (_, mask) => [IsWord(mask) ? null : mask.Of], layout => [.. Sought(layout), .. Paintable(layout).Where(asked => asked.Piece.Kind != PieceKinds.House).Select(asked => asked.Id)]),
                    new FieldRow<SketchLayout, string?>(Layout, $"{path}.of", "id", SketchRules.NamesNothing, Severity.Complaint, new TextThat("renamed: `of` reads this word as the kind or the place, never as the id", _ => false),
                        layout => of(layout).Where(entry => IsWord(entry.Mask) && Sought(layout).Contains(entry.Mask.Of!))
                            .Select(entry => new FieldPlace<string?>($"{entry.Where}.of", entry.Mask.Of, entry.Named, entry.Subjects))),
                ],
            NamesAt(path, of, "side", "side", RequestRules.Unreadable, new TextThat("another side: `across` looks for a piece named in `of` and takes no blocks, as `of: fluid` for water", _ => false),
                (_, mask) => mask.Side == MaskSides.Across && (mask.Blocks is { Count: > 0 } || mask.Groups is { Count: > 0 }) ? [mask.Side] : []),
            NumberAt(path, of, "", "names", new NumberIn("names", Least: 1),
                mask => mask.Kind == MaskKinds.Blocks ? (mask.Of is { Length: > 0 } ? 1 : 0) + (mask.Blocks?.Count ?? 0) + (mask.Groups?.Count ?? 0) : null,
                "a `blocks` mask names `blocks`, `groups` or an id in `of`"),
            NumberAt(path, of, "within", "distance", new NumberIn("blocks", Least: 1, Most: FarthestAcross), mask => mask.Side is MaskSides.Beside or MaskSides.Around ? mask.Within : null),
            NumberAt(path, of, "within", "distance", new NumberIn("blocks", Least: 0, Most: FarthestOver), mask => mask.Side == MaskSides.Across ? mask.Within : null),
            NumberAt(path, of, "within", "distance", new NumberIn("blocks", Least: 1, Most: FarthestUpright), mask => MaskSides.Upright.Contains(mask.Side) ? mask.Within : null),
            new FieldRow<SketchLayout, string?>(Layout, $"{path}.within", "distance", RequestRules.Unread, Severity.Complaint, new TextThat("the farthest block on a `side`; a compass side is the one block next to the place", _ => false),
                layout => of(layout).Where(entry => entry.Mask is { Kind: MaskKinds.Blocks, Within: not null } && (entry.Mask.Side is null or MaskSides.At || MaskSides.Compass.Contains(entry.Mask.Side)))
                    .Select(entry => new FieldPlace<string?>($"{entry.Where}.within", $"{entry.Mask.Within}", $"a mask of {entry.Named}", entry.Subjects))),
            .. new (string Field, Func<MaskJson, double?> Read)[] { ("from", mask => mask.From), ("to", mask => mask.To) }.SelectMany(bound => new[]
            {
                NumberAt(path, of, bound.Field, "course", new NumberIn("", Least: 1), mask => mask.Kind == MaskKinds.Depth ? bound.Read(mask) : null, "a depth counts from the top block, which is 1"),
                NumberAt(path, of, bound.Field, "value", new NumberIn("", Least: 0, Most: 1), mask => mask.Kind == MaskKinds.Cell || MaskKinds.Noises.Contains(mask.Kind) || MaskKinds.Grids.Contains(mask.Kind) ? bound.Read(mask) : null),
            }),
            NumberAt(path, of, "to", "span", new NumberIn("", Least: 0), mask => mask.To - mask.From, "`to` is not less than `from`"),
            NumberAt(path, of, "cellSize", "cell size", new NumberIn("blocks", Least: 1), mask => mask.Kind == MaskKinds.Cell ? mask.CellSize : mask.Kind == MaskKinds.Voronoi || MaskKinds.Grids.Contains(mask.Kind) ? mask.CellSize ?? 0 : null),
            NumberAt(path, of, "scale", "scale", new NumberIn("blocks", Least: TerrainThemeRules.BrushFloor), mask => MaskKinds.Noises.Contains(mask.Kind) ? mask.Scale ?? 0 : null),
            NumberAt(path, of, "octaves", "octaves", new NumberIn("octaves", Least: 1, Most: 8), mask => mask.Octaves),
            NumberAt(path, of, "jitter", "jitter", new NumberIn("", Least: 0, Most: 100), mask => mask.Jitter),
            NumberAt(path, of, "warp", "warp", new NumberIn("blocks", Least: 0), mask => mask.Warp),
            NumberAt(path, of, "rise", "rise", new NumberIn("blocks", Least: 0), mask => mask.Rise),
        ];
    }

    /// <summary>What an outline of a paint rule is <c>of</c>, for which the places have to be known.</summary>
    public static IReadOnlyList<FieldRow<PlacedPaint>> Held { get; } =
    [
        new FieldRow<PlacedPaint, double?>(Layout, "paint[].outline", "outlines", TerrainThemeRules.HeldToNothing, Severity.Complaint, new NumberIn("outlines", Most: 1),
            paint => Outlines(paint, "", outline => (double?)(outline.Type.Length > 0 ? 2 : 1)), Reason: "an outline is drawn, or it is `of` a modifier or a place"),
        new FieldRow<PlacedPaint, string?>(Layout, "paint[].outline.of", "id", TerrainThemeRules.HeldToNothing, Severity.Complaint, new StatedId("map"),
            paint => Outlines(paint, ".of", outline => outline.Of), Ids: paint => Outlined(paint).ToHashSet(StringComparer.Ordinal)),
        new FieldRow<PlacedPaint, string?>(Layout, "paint[].outline.of", "id", TerrainThemeRules.HeldToNothing, Severity.Complaint, new OwnId(),
            paint => Outlines(paint, ".of", outline => outline.Of), Ids: paint => [.. Outlined(paint)]),
    ];

    private static IEnumerable<string> Drawn(StatedOutline outline) =>
        OfOutline.Where(field => field.Value.GetValue(outline) is not null).Select(field => field.Key);

    private static IEnumerable<(PaintRuleJson Rule, int At)> Rules(SketchLayout layout) =>
        (layout.Paint ?? []).Select((rule, at) => (rule, at));

    private static HashSet<string> StandingIds(SketchLayout layout) =>
        [.. Sought(layout), .. Later(layout), .. PieceIds(layout, fluids: false), .. LayoutFields.RecipeNames(layout), .. PaintRuleIds(layout)];

    private static HashSet<string> PaintRuleIds(SketchLayout layout) => [.. Rules(layout).Select(entry => entry.Rule.Id).OfType<string>()];

    private static IEnumerable<StatedMask> Of(SketchLayout layout)
    {
        var growing = Growing(layout);
        return Rules(layout).SelectMany(entry =>
        {
            var grows = growing.Any(rule => rule.At == entry.At);
            string[] grown = grows ? [.. growing.Where(rule => rule.At < entry.At).Select(rule => rule.Rule.Id)] : [];
            return (entry.Rule.Masks ?? []).Select((mask, at) =>
                new StatedMask(mask, $"paint[{entry.At}].masks[{at}]", $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]) { Grown = grown, Grows = grows });
        });
    }

    private static IReadOnlyList<(PaintRuleJson Rule, int At)> Growing(SketchLayout layout)
    {
        if (!Rules(layout).Any(entry => TakesAir(entry.Rule))) return [];
        var (targets, halls) = (Pieces(layout), Halls(layout));
        return [.. Rules(layout).Where(entry => !entry.Rule.Off && Grows(entry.Rule, targets, halls))];
    }

    /// <summary>Whether a mask of <paramref name="rule"/> takes air at the block itself.</summary>
    internal static bool TakesAir(PaintRuleJson rule) =>
        rule.Material is not null && MaskReader.MasksOf([.. (rule.Masks ?? [])], rule.Id).Any(mask => mask is BlockMask { TakesAir: true });

    /// <summary>Whether a mask of <paramref name="rule"/> takes air at the block itself, and none names what it paints.</summary>
    internal static bool Grows(PaintRuleJson rule, IReadOnlyDictionary<string, PaintedPiece> targets, IReadOnlySet<string> halls) =>
        TakesAir(rule) && TargetOf(rule, targets, halls) is null;

    private static FieldRow<SketchLayout> Said(string field, string rule, Severity verdict, FieldTakes<string?> takes, Func<PaintRuleJson, string?> read,
        Func<SketchLayout, IReadOnlySet<string>>? named = null) =>
        new FieldRow<SketchLayout, string?>(Layout, $"paint[].{field}", field.Split('.')[^1], rule, verdict, takes,
            layout =>
            {
                var targets = named?.Invoke(layout);
                return Rules(layout).Where(entry => targets is null || Painting(entry.Rule, targets) is not null)
                    .Select(entry => new FieldPlace<string?>($"paint[{entry.At}].{field}", read(entry.Rule), $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]));
            });

    private static FieldRow<SketchLayout> WordAt(string path, Func<SketchLayout, IEnumerable<StatedMask>> of, string field, string noun, string[] words, Func<MaskJson, string?> read, bool mustState = false) =>
        new FieldRow<SketchLayout, string?>(Layout, $"{path}.{field}", noun, RequestRules.Unreadable, Severity.Refusal, new WordOf(words),
            layout => of(layout).Select(entry => new FieldPlace<string?>($"{entry.Where}.{field}", read(entry.Mask), entry.Named, entry.Subjects)), mustState);

    private static FieldRow<SketchLayout> NamesAt(string path, Func<SketchLayout, IEnumerable<StatedMask>> of, string field, string noun, string rule, FieldTakes<string?> takes, Func<SketchLayout, MaskJson, IEnumerable<string?>> read,
        Func<SketchLayout, IReadOnlyCollection<string>>? ids = null) =>
        new FieldRow<SketchLayout, string?>(Layout, $"{path}.{field}", noun, rule, Severity.Refusal, takes,
            layout => of(layout).SelectMany(entry => read(layout, entry.Mask).Select(name => new FieldPlace<string?>($"{entry.Where}.{field}", name, entry.Named, entry.Subjects))), Ids: ids);

    private static FieldRow<SketchLayout> NumberAt(string path, Func<SketchLayout, IEnumerable<StatedMask>> of, string field, string noun, NumberIn takes, Func<MaskJson, double?> read, string? reason = null)
    {
        var inner = field.Length == 0 ? "" : $".{field}";
        return new FieldRow<SketchLayout, double?>(Layout, $"{path}{inner}", noun, RequestRules.Unreadable, Severity.Refusal, takes,
            layout => of(layout).Select(entry => new FieldPlace<double?>($"{entry.Where}{inner}", read(entry.Mask), $"a mask of {entry.Named}", entry.Subjects)), Reason: reason);
    }

    private static IEnumerable<FieldPlace<TValue>> Outlines<TValue>(PlacedPaint paint, string field, Func<PaintOutlineJson, TValue> read) =>
        Rules(paint.Layout).Where(entry => entry.Rule.Outline is { Of.Length: > 0 })
            .Select(entry => new FieldPlace<TValue>($"paint[{entry.At}].outline{field}", read(entry.Rule.Outline!), $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]));

    private static IEnumerable<string> Outlined(PlacedPaint paint) => (paint.Layout.Modifiers ?? []).Select(modifier => modifier.Id).Concat(paint.Places);

    private static bool IsWord(MaskJson mask) => mask.Of is { } word && PieceKinds.Listed(word);

    private static IEnumerable<string> Sought(SketchLayout layout) =>
        SketchLayout.Stack(layout).Where(layer => !layer.OfPiece).SelectMany(layer => layer.Shapes).Select(shape => shape.Id)
            .Concat((layout.Modifiers ?? []).Select(modifier => modifier.Id)).Concat(PieceIds(layout, fluids: true)).Concat(Houses(layout));

    private static HashSet<string> Later(SketchLayout layout) =>
        [.. SketchLayout.Stack(layout).Where(layer => layer.OfPiece).SelectMany(layer => layer.Shapes).Select(shape => shape.Id)
            .Concat((layout.DrawnPieces ?? []).Select(piece => piece.Id).OfType<string>()).Concat(PieceIds(layout, fluids: false)).Except(Sought(layout))];

    /// <summary>The ids of the houses a layout builds from a style.</summary>
    internal static HashSet<string> Houses(SketchLayout layout) =>
        [.. LayoutFields.Pieces(layout).Where(placement => LayoutFields.Text(placement, "kind") == PieceKinds.House).Select(placement => LayoutFields.Text(placement, "id")).OfType<string>()];

    /// <summary>What a rule may paint by name: each placed piece by id, and each kind.</summary>
    internal static Dictionary<string, PaintedPiece> Pieces(SketchLayout layout)
    {
        var targets = Paintable(layout).Where(entry => !PieceKinds.Listed(entry.Id)).DistinctBy(entry => entry.Id)
            .ToDictionary(entry => entry.Id, entry => entry.Piece, StringComparer.Ordinal);
        var kinds = PartsOf.Select(kind => new PaintedPiece(kind.Key, [.. kind.Value.Union(targets.Values.Where(asked => asked.Kind == kind.Key).SelectMany(asked => asked.Parts))])).ToList();
        foreach (var kind in kinds) targets[kind.Kind] = kind;
        return targets;
    }

    private static IEnumerable<(string Id, PaintedPiece Piece)> Paintable(SketchLayout layout) =>
        LayoutFields.Pieces(layout).Select(placement => (Id: LayoutFields.Text(placement, "id")!, Piece: LayoutFields.Text(placement, "kind") switch
        {
            { } kind when IsOfBlocks(layout, placement) => OfBlocks(layout, placement, kind),
            { } kind when PartsOf.TryGetValue(kind, out var parts) => new PaintedPiece(kind, parts),
            _ => null!,
        })).Where(entry => entry is { Id: not null, Piece: not null });

    private static bool IsOfBlocks(SketchLayout layout, JsonElement placement) =>
        LayoutFields.Text(placement, "kind") is PieceKinds.Object or StatedRecipes.Bridge
        || LayoutFields.Text(RecipeOf(layout, placement), "kind") == StatedRecipes.Kind;

    private static JsonElement RecipeOf(SketchLayout layout, JsonElement placement) =>
        LayoutFields.Text(placement, "recipe") is { } key && layout.Dressing is { ValueKind: JsonValueKind.Object } dressing
        && dressing.TryGetProperty("recipes", out var recipes) && recipes.ValueKind == JsonValueKind.Object
        && recipes.TryGetProperty(key, out var entry) ? entry : default;

    private static PaintedPiece OfBlocks(SketchLayout layout, JsonElement placement, string kind)
    {
        var recipe = RecipeOf(layout, placement);
        var parts = recipe.ValueKind == JsonValueKind.Object && recipe.TryGetProperty("parts", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(part => LayoutFields.Text(part, "name")).OfType<string>().Distinct().ToList() : [];
        return new PaintedPiece(StatedRecipes.KindOf(kind), parts);
    }

    private static MaskJson? Painting(PaintRuleJson rule, IReadOnlySet<string> ids) =>
        (rule.Masks ?? []).FirstOrDefault(mask => AtOf(mask, ids) && !mask!.Not);

    /// <summary>What <paramref name="rule"/> paints by its id, or null for the ground.</summary>
    internal static PaintTarget? TargetOf(PaintRuleJson rule, IReadOnlyDictionary<string, PaintedPiece> targets, IReadOnlySet<string> halls)
    {
        if (Painting(rule, targets.Keys.ToHashSet()) is { Of: { } asked } placed)
            return new PaintTarget(asked, placed.Parts is { Count: > 0 } named ? named : null, Placed: true);
        return Painting(rule, halls) is { Of: { } hall } mask
            ? new PaintTarget(hall, mask.Parts is { Count: > 0 } parts ? parts : Enclosure.PaintedParts, Placed: false) : null;
    }

    private static bool AtOf(MaskJson? mask, IReadOnlySet<string> ids) =>
        mask is { Kind: MaskKinds.Blocks, Of: { } of, Side: null or MaskSides.At } && ids.Contains(of);

    /// <summary>What <paramref name="rule"/> paints, in words: the ground with houses left out, or one thing and its parts.</summary>
    internal static string PaintsOf(PaintRuleJson rule, IReadOnlyDictionary<string, PaintedPiece> targets, IReadOnlySet<string> halls)
    {
        if (Grows(rule, targets, halls)) return "air beside blocks";
        var stated = targets.Where(asked => !PieceKinds.Listed(asked.Key)).ToDictionary();
        var named = (rule.Masks ?? [])
            .Where(mask => mask is { Kind: MaskKinds.Blocks, Side: null or MaskSides.At, Of: not null } && (targets.ContainsKey(mask.Of) || halls.Contains(mask.Of))).ToList();
        if (named.FirstOrDefault(mask => !mask.Not) is not { } painted)
            return stated.Values.Any(asked => asked.Kind == PieceKinds.House) ? "ground, houses left out" : "ground";
        var others = named.Where(mask => !mask.Not && mask.Of != painted.Of && stated.ContainsKey(mask.Of!) && stated.ContainsKey(painted.Of!)).ToList();
        if (others.Count > 0)
            return others.Append(painted).All(mask => targets[mask.Of!].Kind == PieceKinds.House) ? "nothing: two houses" : "nothing: two pieces";
        var kind = targets.TryGetValue(painted.Of!, out var found) ? found.Kind : "hall";
        var parts = painted.Parts is { Count: > 0 } some ? $": {string.Join(", ", some)}" : "";
        var left = named.Where(mask => mask.Not && mask.Of == painted.Of && mask.Parts is { Count: > 0 }).SelectMany(mask => mask.Parts!).ToList();
        return $"{(PieceKinds.Listed(painted.Of!) ? "every" : kind)} {painted.Of}{parts}{(left.Count > 0 ? $", {string.Join(", ", left)} left out" : "")}";
    }

    private static IEnumerable<string> Named(MaskJson mask) => mask.Parts?.Select(part => part ?? "null") ?? [];

    private static FieldRow<SketchLayout>[] PartsOfPaint(string path, Func<SketchLayout, IEnumerable<StatedMask>> of)
    {
        FieldRow<SketchLayout> Parts(FieldTakes<string?> takes, Func<SketchLayout, MaskJson, IEnumerable<string>> read) =>
            NamesAt(path, of, "parts", "part", RequestRules.Unreadable, takes, read);
        IEnumerable<string> OfKind(SketchLayout layout, MaskJson mask, string kind) =>
            mask.Of is { } id && !IsWord(mask) && Pieces(layout).GetValueOrDefault(id)?.Kind == kind && !Recipes(layout).Contains(id) ? Named(mask) : [];
        return
        [
            .. new[] { PieceKinds.Tree, PieceKinds.Boulder, PieceKinds.Cloud }.Select(kind => Parts(new WordOf(PartsOf[kind]), (layout, mask) => OfKind(layout, mask, kind))),
            Parts(new TextThat("a part its recipe states", _ => false), (layout, mask) =>
                mask.Of is { } id && !IsWord(mask) && Recipes(layout).Contains(id) && !Houses(layout).Contains(id) ? Named(mask).Except(Pieces(layout)[id].Parts) : []),
            Parts(new TextThat("a part that one of its kind has", _ => false), (layout, mask) =>
                IsWord(mask) && Pieces(layout).TryGetValue(mask.Of!, out var every) ? Named(mask).Except(every.Parts) : []),
            Parts(new TextThat("the id of a rule of a theme of this map", _ => false), (layout, mask) =>
                mask.Of == PieceKinds.Ground ? Named(mask).Except(TerrainThemeScope.RulesOf(layout)) : []),
            Parts(new TextThat("left out: only a piece painted by its id, or the `ground`, has parts", _ => false),
                (layout, mask) => mask.Parts is not null && (mask.Of is not { } id || id != PieceKinds.Ground && !Pieces(layout).ContainsKey(id) && !Halls(layout).Contains(id)) ? ["parts"] : []),
        ];
    }

    private static HashSet<string> Recipes(SketchLayout layout) =>
        [.. LayoutFields.Pieces(layout).Where(placement => IsOfBlocks(layout, placement)).Select(placement => LayoutFields.Text(placement, "id")).OfType<string>()];

    internal static HashSet<string> Halls(SketchLayout layout) =>
        [.. SketchLayout.Stack(layout).SelectMany(layer => layer.Shapes).Where(shape => shape.Operation == ShapeOperations.Enclose).Select(shape => shape.Id)];

    private static IEnumerable<FieldRow<SketchLayout>> OfGrowingRules()
    {
        FieldRow<SketchLayout> Row(string field, string noun, string rule, Severity verdict, string takes, Func<SketchLayout, PaintRuleJson, IEnumerable<(string Field, string Value)>> read) =>
            new FieldRow<SketchLayout, string?>(Layout, $"paint[].{field}", noun, rule, verdict, new TextThat(takes, _ => false),
                layout => Growing(layout).SelectMany(entry => read(layout, entry.Rule)
                    .Select(found => new FieldPlace<string?>($"paint[{entry.At}].{found.Field}", found.Value, $"paint rule '{entry.Rule.Id}', which lays into the air,", [entry.Rule.Id]))));

        return
        [
            Row("masks", "masks", RequestRules.Unreadable, Severity.Refusal, "a `blocks` mask with a `side` that names what the block grows on or hangs from, as `\"blocks\": [\"grass block\"], \"side\": \"below\"`",
                (_, rule) => MaskReader.MasksOf(rule.Masks, rule.Id).Any(mask => mask is BlockMask { FindsSupport: true } or BesideMask { Wanted: { Not: false, Of: not PieceKinds.Void, NamesSolid: true } }) ? [] : [("masks", "none")]),
            Row("masks[].kind", "kind", RequestRules.Unreadable, Severity.Refusal, "left out: a depth counts from the top of the ground, and the air has none",
                (_, rule) => (rule.Masks ?? []).Index().Where(mask => mask.Item?.Kind == MaskKinds.Depth).Select(mask => ($"masks[{mask.Index}].kind", MaskKinds.Depth))),
            Row("label", "label", RequestRules.Unreadable, Severity.Refusal, "left out: a path is laid on the ground",
                (_, rule) => rule.Label is { } label ? [("label", label)] : []),
            Row("recipe", "field", RequestRules.Unreadable, Severity.Refusal, "left out: a block list is laid into ground, not into the air",
                (_, rule) => rule.Recipe is null ? [] : [("recipe", "recipe")]),
            Row("biome", "field", RequestRules.Unread, Severity.Complaint, "left out: state it on a rule for the ground",
                (_, rule) => rule.Biome is null ? [] : [("biome", "biome")]),
            Row("masks[].of", "id", SketchRules.NamesNothing, Severity.Refusal, "an id of its own: an earlier paint rule and another piece both have this one",
                (layout, rule) => Twice(layout, rule)),
            Row("masks[].of", "id", SketchRules.NamesNothing, Severity.Refusal, "a rule above it in the list: this one is not laid before it",
                (layout, rule) => NotYet(layout, rule)),
        ];

        static IEnumerable<(string Field, string Value)> NotYet(SketchLayout layout, PaintRuleJson rule)
        {
            var growing = Growing(layout);
            var after = growing.SkipWhile(entry => entry.Rule != rule).Select(entry => entry.Rule.Id).ToHashSet();
            after.ExceptWith([.. growing.TakeWhile(entry => entry.Rule != rule).Select(entry => entry.Rule.Id), .. Sought(layout), .. Later(layout)]);
            return (rule.Masks ?? []).Index().Where(mask => mask.Item is { Of: { } id } named && !IsWord(named) && after.Contains(id)).Select(mask => ($"masks[{mask.Index}].of", mask.Item!.Of!));
        }

        static IEnumerable<(string Field, string Value)> Twice(SketchLayout layout, PaintRuleJson rule)
        {
            var before = Growing(layout).TakeWhile(entry => entry.Rule != rule).Select(entry => entry.Rule.Id).ToHashSet();
            before.IntersectWith([.. Sought(layout), .. Later(layout)]);
            return (rule.Masks ?? []).Index().Where(mask => mask.Item?.Of is { } id && before.Contains(id)).Select(mask => ($"masks[{mask.Index}].of", mask.Item!.Of!));
        }
    }

    private static IEnumerable<FieldRow<SketchLayout>> OfHouseRules()
    {
        IEnumerable<(PaintRuleJson Rule, int At, string Piece, string Kind)> OnPieces(SketchLayout layout)
        {
            var targets = Pieces(layout);
            var ids = targets.Keys.ToHashSet();
            return Rules(layout).Where(entry => !entry.Rule.Off).Select(entry => (entry.Rule, entry.At, Piece: Painting(entry.Rule, ids)?.Of!))
                .Where(entry => entry.Piece is not null).Select(entry => (entry.Rule, entry.At, entry.Piece, targets[entry.Piece].Kind));
        }

        yield return new FieldRow<SketchLayout, string?>(Layout, $"{Masks}.kind", "kind", RequestRules.Unreadable, Severity.Refusal,
            new TextThat("left out of a rule that paints a piece by its id: it has no slope and no depth", _ => false),
            layout => OnPieces(layout).SelectMany(entry => (entry.Rule.Masks ?? []).Select((mask, at) => (mask, at))
                .Where(stated => stated.mask is { Kind: MaskKinds.Slope or MaskKinds.Depth })
                .Select(stated => new FieldPlace<string?>($"paint[{entry.At}].masks[{stated.at}].kind", stated.mask!.Kind, $"a mask of paint rule '{entry.Rule.Id}'", [entry.Rule.Id]))));

        yield return new FieldRow<SketchLayout, string?>(Layout, "paint[].patchFloor", "number", RequestRules.Unread, Severity.Complaint,
            new TextThat("left out: a rule that paints a piece by its id is not held to a smallest patch", _ => false),
            layout => OnPieces(layout).Where(entry => entry.Rule.PatchFloor is > 0)
                .Select(entry => new FieldPlace<string?>($"paint[{entry.At}].patchFloor", $"{entry.Rule.PatchFloor}", $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id])));

        yield return new FieldRow<SketchLayout, string?>(Layout, "paint[].label", "label", RequestRules.Unreadable, Severity.Refusal,
            new TextThat("left out: a path is laid before anything stands on it, so move it above the first rule that names a piece", _ => false),
            layout =>
            {
                var targets = Pieces(layout);
                var live = Rules(layout).Where(entry => !entry.Rule.Off).ToList();
                var first = live.FindIndex(entry => !Grows(entry.Rule, targets, Halls(layout)) && (entry.Rule.Masks ?? []).Any(mask => mask?.Of is { } of && targets.ContainsKey(of)));
                return first < 0 ? [] : live.Skip(first).Where(entry => entry.Rule.Label == PaintLabels.Path).Select(entry =>
                    new FieldPlace<string?>($"paint[{entry.At}].label", PaintLabels.Path,
                        $"paint rule '{entry.Rule.Id}', after '{live[first].Rule.Id}'", [entry.Rule.Id]));
            });

        yield return new FieldRow<SketchLayout, string?>(Layout, $"{Masks}.of", "id", SketchRules.DrawsNothing, Severity.Complaint,
            new TextThat("one piece: a block belongs to one, so this rule paints nothing", _ => false),
            layout =>
            {
                var targets = Pieces(layout);
                var ids = targets.Keys.Where(id => !PieceKinds.Listed(id)).ToHashSet();
                return Rules(layout).Select(entry => (entry.Rule, entry.At, Named: (entry.Rule.Masks ?? []).Where(mask => AtOf(mask, ids) && !mask.Not).Select(mask => mask.Of!).Distinct().ToList()))
                    .Where(entry => entry.Named.Count > 1)
                    .Select(entry => new FieldPlace<string?>($"paint[{entry.At}].masks", entry.Named.All(id => targets[id].Kind == PieceKinds.House) ? "two houses" : "two pieces",
                        $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]));
            });

        foreach (var (rule, takes, parts) in new (string Rule, BlockOf Takes, string[]? Parts)[]
        {
            (HouseStyleRules.OreMaterial, HouseStyleFields.NoOre, null),
            (HouseStyleRules.SurfacingWall, HouseStyleFields.NoSurfacing, Walls),
            (HouseStyleRules.SnowAndIce, HouseStyleFields.NoFrozen, [.. Walls, StampParts.Roof, StampParts.Verge, StampParts.Canopy, StampParts.CanopyVerge, StampParts.PorchPost, StampParts.Rail]),
            (HouseStyleRules.GlowstoneLight, HouseStyleFields.NoBareLight, null),
        })
            yield return new FieldRow<SketchLayout, IReadOnlyList<(int Id, int Data)>?>(Layout, "paint[].material", "block", rule, Severity.Complaint, takes,
                layout => OnPieces(layout).Where(entry => entry.Kind == PieceKinds.House && (parts is null || Reaches(entry.Rule, entry.Piece, parts)))
                    .Select(entry => new FieldPlace<IReadOnlyList<(int Id, int Data)>?>($"paint[{entry.At}].material", LaidBy(entry.Rule), $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id])));

        yield return new FieldRow<SketchLayout, IReadOnlyList<(int Id, int Data)>?>(Layout, "paint[].material", "block", HouseStyleRules.RoofMaterial, Severity.Complaint, HouseStyleFields.NoRoofing,
            layout => OnRoofs(layout).Select(entry => new FieldPlace<IReadOnlyList<(int Id, int Data)>?>($"paint[{entry.At}].material",
                MaterialOf(entry.Rule) is LaidLogMaterial ? null : LaidBy(entry.Rule), $"paint rule '{entry.Rule.Id}' on a roof", [entry.Rule.Id])));

        yield return new FieldRow<SketchLayout, string?>(Layout, "paint[].material.kind", "material kind", HouseStyleRules.RoofMaterial, Severity.Complaint,
            new WordOf([MaterialKind.Solid, MaterialKind.LaidLog]),
            layout => OnRoofs(layout).Select(entry => new FieldPlace<string?>($"paint[{entry.At}].material.kind",
                MaterialOf(entry.Rule) is { } material ? Materials.KindOf(material) : null, $"paint rule '{entry.Rule.Id}' on a roof", [entry.Rule.Id])));

        IEnumerable<(PaintRuleJson Rule, int At, string Piece, string Kind)> OnRoofs(SketchLayout layout) => OnPieces(layout)
            .Where(entry => entry.Kind == PieceKinds.House && Reaches(entry.Rule, entry.Piece, [StampParts.Roof, StampParts.Verge, StampParts.Canopy, StampParts.CanopyVerge]));
    }

    private static bool Reaches(PaintRuleJson rule, string house, string[] parts)
    {
        var masks = (rule.Masks ?? []).Where(mask => mask.Of == house && mask.Side is null or MaskSides.At).ToList();
        var named = masks.FirstOrDefault(mask => !mask.Not)?.Parts ?? [.. StampParts.OfHouse];
        var left = masks.Where(mask => mask.Not).SelectMany(mask => mask.Parts ?? [.. StampParts.OfHouse]);
        return named.Except(left).Any(parts.Contains);
    }

    private static IReadOnlyList<(int Id, int Data)>? LaidBy(PaintRuleJson rule) => MaterialOf(rule) is { } material ? [.. Materials.Laid(material)] : null;

    private static TerrainMaterial? MaterialOf(PaintRuleJson rule) => TerrainThemeScope.MaterialIn(rule.Material);

    private static IEnumerable<string> PieceIds(SketchLayout layout, bool fluids) =>
        LayoutFields.Pieces(layout).Where(placement => LayoutFields.Text(placement, "kind") == PieceKinds.Fluid == fluids).Select(placement => LayoutFields.Text(placement, "id")).OfType<string>();
}
