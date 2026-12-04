using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A wall run states its <c>length</c> where it stated a <c>width</c>. Every stored <c>wallRun</c> and
/// <c>wallDiagonal</c> material is carried, at any depth of any stored document (<see cref="StoredJson"/>): the
/// key of each entry of its <c>runs</c> is renamed and its number kept. No other <c>width</c> is touched.
/// Forward-only.
/// </summary>
[Migration(100, "A wall run states its length")]
public sealed class M0100_WallRunLength : Migration
{
    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"runs\"", Carry));

    public override void Down() { }

    internal static void Carry(JsonSpan document, JsonEdits edits)
    {
        foreach (var material in document.Objects())
        {
            if (material.Member("kind")?.Value.Text is not ("wallRun" or "wallDiagonal")) continue;
            if (material.Member("runs")?.Value is not { IsArray: true } runs) continue;
            foreach (var run in runs.Items)
                if (run.Member("width") is { } width && run.Member("length") is null)
                    edits.Rename(width, "length");
        }
    }
}
