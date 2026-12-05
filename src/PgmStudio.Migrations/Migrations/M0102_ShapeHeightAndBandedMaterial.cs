using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A shape, a room's ground and a refinement's patch state their thickness as <c>height</c>, where they stated
/// <c>base_height</c>, and a band stack material is the kind <c>banded</c>, where it was <c>layered</c>. Both are
/// carried in every stored document (<see cref="StoredJson"/>) at any depth, and the library's
/// <c>style.kind</c> column with them.
///
/// <para>A <c>base_height</c> is renamed wherever it stands. An object stating a <c>height</c> beside it has
/// two answers to one question, and the migration stops there rather than choose.</para>
///
/// <para>A <c>layered</c> material is restated <c>banded</c>. One stating its bands as a bare <c>layers</c>
/// list and no <c>stack</c> has the list carried into a <c>stack</c> that holds, each band and its thickness
/// kept as written. Forward-only.</para>
/// </summary>
[Migration(102, "A shape's base_height is its height, and a layered material is banded")]
public sealed class M0102_ShapeHeightAndBandedMaterial : Migration
{
    public override void Up()
    {
        Execute.WithConnection((conn, tx) =>
        {
            StoredJson.Rewrite(conn, tx, "\"base_height\"", CarryHeight);
            StoredJson.Rewrite(conn, tx, "\"layered\"", CarryBanded);
        });
        Execute.Sql("UPDATE style SET kind = 'banded' WHERE kind = 'layered'");
    }

    public override void Down() { }

    internal static void CarryHeight(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            if (holder.Member("base_height") is not { } thickness) continue;
            if (holder.Member("height") is not null)
                throw new InvalidOperationException(
                    "A stored object states both `base_height` and `height`, and only one can be its height"
                    + (holder.Member("id")?.Value.Text is { } id ? $" (id `{id}`)." : "."));
            edits.Rename(thickness, "height");
        }
    }

    internal static void CarryBanded(JsonSpan document, JsonEdits edits)
    {
        foreach (var material in document.Objects())
        {
            if (material.Member("kind") is not { Value: { Type: JsonTokenType.String, Text: "layered" } kind }) continue;
            edits.Restate(kind, "banded");
            if (material.Member("stack") is not null
                || material.Member("layers") is not { Value.IsArray: true } layers) continue;
            edits.Rename(layers, "stack");
            edits.Insert(layers.Value.Start, "{\"bands\":");
            edits.Insert(layers.Value.End, ",\"ending\":\"hold\"}");
        }
    }
}
