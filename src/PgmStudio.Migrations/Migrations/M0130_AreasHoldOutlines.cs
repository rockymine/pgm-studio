using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored ground cover, pool and basin holds its points as an <c>outline</c> of the type polygon.</summary>
[Migration(130, "Ground covers, pools and basins hold outlines")]
public sealed class M0130_AreasHoldOutlines : Migration
{
    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"props\"", CarryAreas));

    public override void Down() { }

    internal static void CarryAreas(JsonSpan document, JsonEdits edits)
    {
        if ((document.Member("dressing")?.Value ?? document).Member("props")?.Value is not { IsArray: true } props) return;
        foreach (var prop in props.Items)
        {
            if (!IsArea(prop) || prop.Member("points") is not { Value.IsArray: true } points || prop.Member("outline") is not null) continue;
            edits.Insert(points.Start, "\"outline\":{\"type\":\"polygon\",");
            edits.Rename(points, "vertices");
            edits.Insert(points.Value.End, "}");
        }
    }

    private static bool IsArea(JsonSpan prop) => prop.Member("kind")?.Value.Text switch
    {
        "flora" => true,
        "fluid" => prop.Member("shape")?.Value.Text?.ToLowerInvariant() is "pool" or "basin",
        _ => false,
    };
}
