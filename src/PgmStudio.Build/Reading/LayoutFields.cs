using System.Text.Json;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The checked fields of a sketch layout, its shapes aside.</summary>
public static class LayoutFields
{
    private const string Layout = "layout";

    /// <summary>The fields a layout is held to at every write.</summary>
    public static IReadOnlyList<FieldRow<SketchLayout>> Rows { get; } =
    [
        new FieldRow<SketchLayout, string?>(Layout, "dressing.pieces[].recipe", "recipe", SketchRules.RecipeNotStated, Severity.Refusal,
            new StatedId(), RecipesNamed, Ids: RecipesStated),
        new FieldRow<SketchLayout, string?>(Layout, "layers[].layout.groups[].shapeIds", "shape", SketchRules.NamesNothing, Severity.Complaint,
            new StatedId(), layout => Groups(layout).SelectMany(entry => entry.Group.ShapeIds.Select(named =>
                new FieldPlace<string?>($"{entry.Where}.shapeIds", named, $"group '{entry.Group.Id}'", Subject(entry.Group.Id)))),
            MustState: true, Ids: layout => Shapes(layout).Select(drawn => drawn.Shape.Id).Where(id => id.Length > 0).ToHashSet(StringComparer.Ordinal)),
        new FieldRow<SketchLayout, string?>(Layout, "layers[].layout.groups[].id", "id", SketchRules.GroupIdTwice, Severity.Complaint,
            new OwnId(), layout => Groups(layout).Select(entry =>
                new FieldPlace<string?>($"{entry.Where}.id", entry.Group.Id, $"a group on layer '{entry.Layer}'", Subject(entry.Group.Id))),
            Ids: layout => [.. Groups(layout).Select(entry => entry.Group.Id).OfType<string>()]),
        new FieldRow<SketchLayout, string?>(Layout, "modifiers[].op", "operation", RequestRules.Unreadable, Severity.Refusal,
            new WordOf(ModifierOps.All), layout => (layout.Modifiers ?? []).Select((modifier, at) =>
                new FieldPlace<string?>($"modifiers[{at}].op", modifier.Op, $"modifier '{modifier.Id}'", [modifier.Id])),
            MustState: true),
        new FieldRow<SketchLayout, string?>(Layout, "pieces[].id", "id", SketchRules.PieceIdTwice, Severity.Refusal,
            new OwnId(), layout => Pieces(layout, "id", piece => piece.Id), MustState: true,
            Ids: layout => [.. PieceIds(layout)]),
        new FieldRow<SketchLayout, string?>(Layout, "pieces[].kind", "kind", SketchRules.PieceKindUnknown, Severity.Refusal,
            new WordOf(PieceKinds.All), layout => Pieces(layout, "kind", piece => piece.Kind), MustState: true),
        new FieldRow<SketchLayout, string?>(Layout, "layers[].piece", "piece", SketchRules.PieceNotStated, Severity.Refusal,
            new StatedId(), layout => SketchLayout.Stack(layout).Select((layer, index) =>
                new FieldPlace<string?>($"layers[{index}].piece", layer.Piece, $"layer '{layer.Id}'", Subject(layer.Id))),
            Ids: layout => PieceIds(layout).ToHashSet(StringComparer.Ordinal)),
        new FieldRow<SketchLayout, string?>(Layout, "layers[].layout.shapes[].theme", "theme", SketchRules.NamesNothing, Severity.Complaint,
            new StatedId(), layout => Shapes(layout).Select(drawn =>
                new FieldPlace<string?>("themes", drawn.Shape.Theme, drawn.Named, drawn.Subjects)), Ids: Palettes),
        new FieldRow<SketchLayout, string?>(Layout, "mapTheme", "theme", SketchRules.NamesNothing, Severity.Complaint,
            new StatedId(), layout => [new("mapTheme", layout.MapTheme, "the layout's `mapTheme`")], Ids: Palettes),
        .. ModifierFields.Masks,
        .. ModifierFields.Listings,
        .. PaintRuleFields.Rows,
        .. PlacementFields.Rows,
    ];

    /// <summary>What a finished layout has to state at least one of.</summary>
    public static FieldRow<SketchLayout> Finish { get; } =
        new FieldRow<SketchLayout, object?>(Layout, "themes, modifiers or dressing.pieces", "themes, terraform or pieces",
            SketchRules.NoFinish, Severity.Complaint, new AnyValue(),
            layout => [new("themes", layout.Themes is { Count: > 0 } || layout.Modifiers is { Count: > 0 } || Pieces(layout).Any() ? layout : null, "the layout")],
            MustState: true);

    /// <summary>Every shape of a layout with the path to it.</summary>
    internal static IEnumerable<DrawnShape> Shapes(SketchLayout layout) =>
        SketchLayout.Stack(layout).SelectMany((layer, index) =>
            layer.Shapes.Select((shape, at) => new DrawnShape(shape, $"layers[{index}].layout.shapes[{at}]")));

    /// <summary>Every group of a layout with its layer and the path to it.</summary>
    internal static IEnumerable<(SketchGroup Group, string Layer, string Where)> Groups(SketchLayout layout) =>
        SketchLayout.Stack(layout).SelectMany((layer, index) =>
            layer.Groups.Select((group, at) => (group, layer.Id ?? $"layer{index}", $"layers[{index}].layout.groups[{at}]")));

    /// <summary>The ids of the layers a stored layout has.</summary>
    public static IReadOnlyCollection<string> LayerIds(string layoutJson) =>
        [.. SketchLayout.Stack(SketchLayout.Stated(layoutJson)).Select(layer => layer.Id).OfType<string>()];

    /// <summary>The ids of the shapes a layout draws, layer by layer.</summary>
    public static IReadOnlyList<string> ShapeIds(string layoutJson) =>
        [.. SketchLayout.Stack(SketchLayout.Stated(layoutJson)).SelectMany(layer => layer.Shapes).Select(shape => shape.Id)];

    private static IEnumerable<FieldPlace<string?>> Pieces(SketchLayout layout, string field, Func<SketchPiece, string?> read) =>
        (layout.DrawnPieces ?? []).Select((piece, index) => new FieldPlace<string?>($"pieces[{index}].{field}", read(piece),
            piece.Id is { Length: > 0 } id ? $"piece '{id}'" : $"`pieces[{index}]`", Subject(piece.Id)));

    private static IEnumerable<string> PieceIds(SketchLayout layout) =>
        (layout.DrawnPieces ?? []).Select(piece => piece.Id).OfType<string>();

    private static IReadOnlyCollection<string> Palettes(SketchLayout layout) =>
        (IReadOnlyCollection<string>?)layout.Themes?.Keys ?? [];

    internal static IEnumerable<JsonElement> Pieces(SketchLayout layout) =>
        layout.Dressing is { ValueKind: JsonValueKind.Object } dressing && dressing.TryGetProperty("pieces", out var placements)
        && placements.ValueKind == JsonValueKind.Array ? placements.EnumerateArray() : [];

    /// <summary>The names of the recipes a layout states.</summary>
    internal static IReadOnlyCollection<string> RecipeNames(SketchLayout layout) => RecipesStated(layout);

    private static IReadOnlyCollection<string> RecipesStated(SketchLayout layout) =>
        layout.Dressing is { ValueKind: JsonValueKind.Object } dressing && dressing.TryGetProperty("recipes", out var recipes)
        && recipes.ValueKind == JsonValueKind.Object ? recipes.EnumerateObject().Select(entry => entry.Name).ToHashSet(StringComparer.Ordinal) : [];

    private static IEnumerable<FieldPlace<string?>> RecipesNamed(SketchLayout layout) =>
        Pieces(layout).Select((placed, at) => (placed, at))
            .Where(entry => Text(entry.placed, "kind") is PieceKinds.Tree or PieceKinds.Boulder or PieceKinds.House or PieceKinds.Object or StatedRecipes.Bridge)
            .Select(entry =>
            {
                var id = Text(entry.placed, "id") ?? $"#{entry.at}";
                return new FieldPlace<string?>($"dressing.pieces[{entry.at}].recipe", Text(entry.placed, "recipe"), $"piece '{id}'", [id]);
            });

    internal static string? Text(JsonElement placed, string field) =>
        placed.ValueKind == JsonValueKind.Object && placed.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static IReadOnlyList<string>? Subject(string? id) => id is { Length: > 0 } ? [id] : null;
}
