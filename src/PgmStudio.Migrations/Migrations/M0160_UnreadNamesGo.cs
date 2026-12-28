using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Takes the names no reader reads out of every stored layout and refinement; there is no way back.</summary>
[Migration(160, "Unread names go")]
public sealed class M0160_UnreadNamesGo : Migration
{
    private static readonly string[] ShapeNames = ["intentRef", "base_height", "camber", "deck", "thick", "tube", "mirrors"];

    private static readonly string[] PropNames = ["routeStandoff"];

    private static readonly string[] FluidNames = ["material", "edge", "form"];

    private static readonly string[] Needles =
    [
        .. ShapeNames, .. PropNames, .. FluidNames, "width", "bendShapes",
    ];

    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        foreach (var needle in Needles) StoredJson.Rewrite(conn, tx, $"\"{needle}\"", Removed);
    });

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Takes the unread names out of one stored layout or refinement; any other document is left as it is.</summary>
    /// <param name="root">The document.</param>
    /// <param name="edits">What is taken out.</param>
    internal static void Removed(JsonSpan root, JsonEdits edits)
    {
        if (!root.IsObject) return;
        var layout = root.Member("layers") is { Value.IsArray: true };
        foreach (var shape in Shapes(root, layout)) Take(edits, shape, ShapeNames);
        foreach (var modifier in Items(root, "modifiers")) Take(edits, modifier, ["width"]);
        foreach (var prop in Items(root.Member("dressing")?.Value, "props"))
            Take(edits, prop, prop.Member("kind")?.Value.Text == "fluid" ? [.. PropNames, .. FluidNames] : PropNames);
        if (!layout) Take(edits, root, ["bendShapes"]);
    }

    private static IEnumerable<JsonSpan> Shapes(JsonSpan root, bool layout) => layout
        ? Items(root, "layers").SelectMany(layer => Items(layer.Member("layout")?.Value, "shapes"))
        : Items(root, "addShapes").Concat(Items(root, "addLayers").SelectMany(layer => Items(layer, "shapes")));

    private static IEnumerable<JsonSpan> Items(JsonSpan? holder, string name) =>
        holder?.Member(name) is { Value.IsArray: true } list ? list.Value.Items.Where(item => item.IsObject) : [];

    private static void Take(JsonEdits edits, JsonSpan holder, IReadOnlyCollection<string> names)
    {
        if (holder.Members.Any(member => names.Contains(member.Name))) edits.Remove(holder, names);
    }
}
