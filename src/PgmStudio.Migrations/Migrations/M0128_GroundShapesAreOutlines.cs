using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored ground shape drawn as a circle states an ellipse, and one drawn as a lasso a polygon.</summary>
[Migration(128, "Ground shapes are outlines")]
public sealed class M0128_GroundShapesAreOutlines : Migration
{
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"shapes\"", NameOutlines));

    public override void Down() { }

    internal static void NameOutlines(JsonSpan document, JsonEdits edits)
    {
        foreach (var layer in document.Member("layers")?.Value.Items ?? [])
            foreach (var shape in layer.Member("layout")?.Value.Member("shapes")?.Value.Items ?? [])
                if (shape.Member("type")?.Value is { Text: "circle" or "lasso" } kind)
                    edits.Restate(kind, kind.Text == "circle" ? "ellipse" : "polygon");
    }
}
