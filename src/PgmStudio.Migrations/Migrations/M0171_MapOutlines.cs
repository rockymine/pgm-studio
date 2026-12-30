using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored area of a modifier's mask that states the type <c>board</c> states <c>map</c>.</summary>
[Migration(171, "The outline of all ground is called map")]
public sealed class M0171_MapOutlines : Migration
{
    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"board\"", RenameAreas));

    public override void Down() { }

    private static void RenameAreas(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
            if (holder.Member("mask")?.Value.Member("areas")?.Value is { IsArray: true } areas)
                foreach (var area in areas.Items)
                    if (area.Member("type")?.Value is { Text: "board" } type)
                        edits.Restate(type, "map");
    }
}
