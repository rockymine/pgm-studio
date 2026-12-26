using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored monument and core states <c>height</c> in place of <c>float</c> and <c>grounded</c>.</summary>
[Migration(133, "Goals state a height")]
public sealed class M0133_GoalsStateHeight : Migration
{
    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"anchor\"", CarryHeights));

    public override void Down() { }

    internal static void CarryHeights(JsonSpan document, JsonEdits edits)
    {
        foreach (var slice in new[] { "destroyables", "cores" })
            if (document.Member(slice)?.Value is { IsArray: true } goals)
                foreach (var goal in goals.Items.Where(goal => goal.IsObject)) Carry(goal, edits);
    }

    private static void Carry(JsonSpan goal, JsonEdits edits)
    {
        var (over, grounded) = (goal.Member("float"), goal.Member("grounded"));
        var gone = new HashSet<string>();
        if (goal.Member("height") is { Value.Type: System.Text.Json.JsonTokenType.Number }) gone.Add("height");
        if (grounded is { Value.Type: System.Text.Json.JsonTokenType.True }
            && goal.Member("anchor")?.Value.Member("y")?.Value.Number is { } course)
        {
            edits.Rename(grounded, "height");
            edits.Replace(grounded.Value, $"{{\"at\":{(int)Math.Floor(course)}}}");
            gone.Add("float");
        }
        else
        {
            if (over is { Value.Number: { } blocks })
            {
                edits.Rename(over, "height");
                edits.Replace(over.Value, $"{{\"over\":{(int)blocks}}}");
            }
            if (grounded is not null) gone.Add("grounded");
        }
        if (gone.Count > 0) edits.Remove(goal, gone);
    }
}
