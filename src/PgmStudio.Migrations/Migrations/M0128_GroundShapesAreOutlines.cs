using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every ground shape of a stored layout or refinement drawn as a circle states an ellipse, and one drawn as a lasso a polygon.</summary>
[Migration(128, "Ground shapes are outlines")]
public sealed class M0128_GroundShapesAreOutlines : Migration
{
    public override void Up() => Execute.WithConnection((conn, tx) =>
    {
        StoredJson.Rewrite(conn, tx, "\"circle\"", NameOutlines);
        StoredJson.Rewrite(conn, tx, "\"lasso\"", NameOutlines);
    });

    public override void Down() { }

    internal static void NameOutlines(JsonSpan document, JsonEdits edits)
    {
        var laid = Listed(document, "layers").SelectMany(layer => layer.Member("layout") is { } layout ? Listed(layout.Value, "shapes") : []);
        var added = Listed(document, "addLayers").SelectMany(layer => Listed(layer, "shapes")).Concat(Listed(document, "addShapes"));
        var merged = new[] { "shapePropsById", "shapePropsByHeight" }
            .SelectMany(name => document.Member(name)?.Value.Members ?? []).Select(member => member.Value);
        foreach (var shape in laid.Concat(added).Concat(merged))
            if (shape.Member("type")?.Value is { Text: "circle" or "lasso" } kind)
                edits.Restate(kind, kind.Text == "circle" ? "ellipse" : "polygon");
    }

    private static List<JsonSpan> Listed(JsonSpan holder, string name) => holder.Member(name)?.Value.Items ?? [];
}
