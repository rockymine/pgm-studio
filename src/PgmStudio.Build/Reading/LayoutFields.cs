using System.Text.Json;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>The paint of a layout with the ids of the map's places.</summary>
/// <param name="Layout">The layout that states the paint rules.</param>
/// <param name="Places">The ids the places document states.</param>
public sealed record PlacedPaint(SketchLayout Layout, IReadOnlyCollection<string> Places);

/// <summary>The checked fields of a sketch layout, its shapes aside.</summary>
public static class LayoutFields
{
    private const string Layout = "layout";

    /// <summary>The fields a layout is held to at every write.</summary>
    public static IReadOnlyList<FieldRow<SketchLayout>> Rows { get; } =
    [
        new FieldRow<SketchLayout, string?>(Layout, "dressing.props[].style", "recipe", SketchRules.RecipeNotStated, Severity.Refusal,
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
        new FieldRow<SketchLayout, string?>(Layout, "things[].id", "id", SketchRules.ThingIdTwice, Severity.Refusal,
            new OwnId(), layout => Pieces(layout, "id", piece => piece.Id), MustState: true,
            Ids: layout => [.. PieceIds(layout)]),
        new FieldRow<SketchLayout, string?>(Layout, "things[].kind", "kind", SketchRules.ThingKindUnknown, Severity.Refusal,
            new WordOf(PieceKinds.All), layout => Pieces(layout, "kind", piece => piece.Kind), MustState: true),
        new FieldRow<SketchLayout, string?>(Layout, "layers[].thing", "thing", SketchRules.ThingNotStated, Severity.Refusal,
            new StatedId(), layout => SketchLayout.Stack(layout).Select((layer, index) =>
                new FieldPlace<string?>($"layers[{index}].thing", layer.Piece, $"layer '{layer.Id}'", Subject(layer.Id))),
            Ids: layout => PieceIds(layout).ToHashSet(StringComparer.Ordinal)),
        new FieldRow<SketchLayout, string?>(Layout, "layers[].layout.shapes[].theme", "palette", SketchRules.NamesNothing, Severity.Complaint,
            new StatedId(), layout => Shapes(layout).Select(drawn =>
                new FieldPlace<string?>("themes", drawn.Shape.Theme, drawn.Named, drawn.Subjects)), Ids: Palettes),
        new FieldRow<SketchLayout, string?>(Layout, "mapTheme", "palette", SketchRules.NamesNothing, Severity.Complaint,
            new StatedId(), layout => [new("mapTheme", layout.MapTheme, "the layout's `mapTheme`")], Ids: Palettes),
        .. ModifierFields.Masks,
        .. OutlineFields.Rows<SketchLayout>(
            new OutlineUse(Layout, "paint[].outline", OutlineKinds.Painted, SketchRules.NamesNothing, SketchRules.DrawsNothing, Severity.Complaint, [OutlineKinds.Polygon]),
            layout => Rules(layout).Where(entry => entry.Rule.Outline is not null)
                .Select(entry => new OutlineAt(entry.Rule.Outline!, $"paint[{entry.At}].outline", $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]))),
        new FieldRow<SketchLayout, double?>(Layout, "paint[].replaces", "blocks", SketchRules.DrawsNothing, Severity.Complaint,
            new NumberIn("blocks", Least: 1), layout => Rules(layout).Where(entry => entry.Rule.Replaces is not null)
                .Select(entry => new FieldPlace<double?>($"paint[{entry.At}].replaces", entry.Rule.Replaces!.Count, $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]))),
        new FieldRow<SketchLayout, double?>(Layout, "paint[].replaces[].id", "block", SketchRules.NamesNothing, Severity.Refusal,
            new NumberIn("", Least: 1, Most: 255), layout => Rules(layout).SelectMany(entry => (entry.Rule.Replaces ?? []).Select((block, at) =>
                new FieldPlace<double?>($"paint[{entry.At}].replaces[{at}].id", block?.Id, $"paint rule '{entry.Rule.Id}'", [entry.Rule.Id]))), MustState: true),
    ];

    /// <summary>What a finished layout has to state at least one of.</summary>
    public static FieldRow<SketchLayout> Finish { get; } =
        new FieldRow<SketchLayout, object?>(Layout, "themes, modifiers or dressing.props", "palettes, terraform or props",
            SketchRules.NoFinish, Severity.Complaint, new AnyValue(),
            layout => [new("themes", layout.Themes is { Count: > 0 } || layout.Modifiers is { Count: > 0 } || Props(layout).Any() ? layout : null, "the layout")],
            MustState: true);

    /// <summary>What a paint rule held to a modifier, a place or a fluid names.</summary>
    public static IReadOnlyList<FieldRow<PlacedPaint>> Near { get; } =
    [
        new FieldRow<PlacedPaint, double?>(Layout, "paint[].near", "names", TerrainThemeRules.HeldToNothing, Severity.Complaint,
            new NumberIn("names", Least: 1, Most: 1),
            paint => Held(paint, "", near => (double?)((near.Modifier is { Length: > 0 } ? 1 : 0) + (near.Place is { Length: > 0 } ? 1 : 0) + (near.Fluid is { Length: > 0 } ? 1 : 0))),
            Reason: "`near` takes one modifier, place or fluid"),
        new FieldRow<PlacedPaint, string?>(Layout, "paint[].near.modifier", "modifier", TerrainThemeRules.HeldToNothing, Severity.Complaint,
            new StatedId(), paint => Held(paint, ".modifier", near => near is { Place: null or "", Fluid: null or "" } ? near.Modifier : null),
            Ids: paint => (paint.Layout.Modifiers ?? []).Select(modifier => modifier.Id).ToHashSet(StringComparer.Ordinal)),
        new FieldRow<PlacedPaint, string?>(Layout, "paint[].near.place", "place", TerrainThemeRules.HeldToNothing, Severity.Complaint,
            new StatedId("map"), paint => Held(paint, ".place", near => near is { Modifier: null or "", Fluid: null or "" } ? near.Place : null),
            Ids: paint => paint.Places),
        new FieldRow<PlacedPaint, string?>(Layout, "paint[].near.fluid", "fluid", TerrainThemeRules.HeldToNothing, Severity.Complaint,
            new StatedId(), paint => Held(paint, ".fluid", near => near is { Modifier: null or "", Place: null or "" } ? near.Fluid : null),
            Ids: paint => Props(paint.Layout).Where(prop => Text(prop, "kind") == "fluid").Select(prop => Text(prop, "id"))
                .Concat((paint.Layout.Modifiers ?? []).Where(modifier => modifier.Op is ModifierOps.River or ModifierOps.Coast)
                    .Select(modifier => (string?)modifier.Id))
                .OfType<string>().ToHashSet(StringComparer.Ordinal)),
    ];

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
        (layout.DrawnPieces ?? []).Select((piece, index) => new FieldPlace<string?>($"things[{index}].{field}", read(piece),
            piece.Id is { Length: > 0 } id ? $"thing '{id}'" : $"`things[{index}]`", Subject(piece.Id)));

    private static IEnumerable<string> PieceIds(SketchLayout layout) =>
        (layout.DrawnPieces ?? []).Select(piece => piece.Id).OfType<string>();

    private static IReadOnlyCollection<string> Palettes(SketchLayout layout) =>
        (IReadOnlyCollection<string>?)layout.Themes?.Keys ?? [];

    private static IEnumerable<FieldPlace<TValue>> Held<TValue>(PlacedPaint paint, string field, Func<PaintNearJson, TValue> read) =>
        (paint.Layout.Paint ?? []).Select((rule, at) => (rule, at)).Where(entry => entry.rule.Near is not null)
            .Select(entry => new FieldPlace<TValue>($"paint[{entry.at}].near{field}", read(entry.rule.Near!), $"paint rule '{entry.rule.Id}'", [entry.rule.Id]));

    private static IEnumerable<(SketchPaintRuleJson Rule, int At)> Rules(SketchLayout layout) =>
        (layout.Paint ?? []).Select((rule, at) => (rule, at)).Where(entry => entry.rule is not null);

    private static IEnumerable<JsonElement> Props(SketchLayout layout) =>
        layout.Dressing is { ValueKind: JsonValueKind.Object } dressing && dressing.TryGetProperty("props", out var props)
        && props.ValueKind == JsonValueKind.Array ? props.EnumerateArray() : [];

    private static IReadOnlyCollection<string> RecipesStated(SketchLayout layout) =>
        layout.Dressing is { ValueKind: JsonValueKind.Object } dressing && dressing.TryGetProperty("styles", out var styles)
        && styles.ValueKind == JsonValueKind.Object ? styles.EnumerateObject().Select(entry => entry.Name).ToHashSet(StringComparer.Ordinal) : [];

    private static IEnumerable<FieldPlace<string?>> RecipesNamed(SketchLayout layout) =>
        Props(layout).Select((prop, at) => (prop, at))
            .Where(entry => Text(entry.prop, "kind") is "tree" or "boulder" or "house")
            .Select(entry =>
            {
                var id = Text(entry.prop, "id") ?? $"#{entry.at}";
                return new FieldPlace<string?>($"dressing.props[{entry.at}].style", Text(entry.prop, "style"), $"prop '{id}'", [id]);
            });

    private static string? Text(JsonElement prop, string field) =>
        prop.ValueKind == JsonValueKind.Object && prop.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static IReadOnlyList<string>? Subject(string? id) => id is { Length: > 0 } ? [id] : null;
}
