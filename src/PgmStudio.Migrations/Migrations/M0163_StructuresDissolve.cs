using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Lifts a stored intent's <c>structures</c> to lists of their own, and states a chest's <c>turn</c>.</summary>
[Migration(163, "Structures dissolve and chests state turn")]
public sealed class M0163_StructuresDissolve : Migration
{
    /// <inheritdoc/>
    public override void Up() => Execute.WithConnection((conn, tx) =>
        StoredJson.Rewrite(conn, tx, "\"structures\"", Carried));

    /// <inheritdoc/>
    public override void Down() { }

    /// <summary>Carries one stored document, leaving one without structures as it is.</summary>
    internal static void Carried(JsonSpan root, JsonEdits edits)
    {
        if (!root.IsObject || root.Member("structures") is not { } structures) return;
        if (!structures.Value.IsObject || structures.Value.Members.Count == 0)
        {
            edits.Remove(root, structures);
            return;
        }

        edits.Cut(structures.Start, structures.Value.Start + 1);
        edits.Cut(structures.Value.End - 1, structures.Value.End);
        if (structures.Value.Member("chests") is not { Value.IsArray: true } chests) return;
        foreach (var chest in chests.Value.Items.Where(item => item.IsObject))
        {
            if (chest.Member("facing") is { } facing)
            {
                edits.Rename(facing, "turn");
                edits.Replace(facing.Value, $"{Turn(facing.Value.Text)}");
            }
            else if (chest.Member("turn") is null) edits.Insert(chest.Start + 1, "\"turn\":180,");
        }
    }

    private static int Turn(string? side) => side switch
    {
        "north" => 0,
        "east" => 90,
        "west" => 270,
        _ => 180,
    };
}
