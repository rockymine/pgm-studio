using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored chest and cloud prop states its placement as turn and height: a chest's facing becomes its turn, a course becomes <c>{"at": y}</c>.</summary>
[Migration(113, "Point props state one placement")]
public sealed class M0113_PointPropsStateOnePlacement : Migration
{
    private static readonly Dictionary<string, int> Turns = new(StringComparer.Ordinal)
    {
        ["north"] = 0,
        ["east"] = 90,
        ["south"] = 180,
        ["west"] = 270,
    };

    public override void Up()
    {
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"chest\"", CarryPlacements));
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"cloud\"", CarryPlacements));
    }

    public override void Down() { }

    internal static void CarryPlacements(JsonSpan document, JsonEdits edits)
    {
        foreach (var prop in document.Objects())
        {
            if (prop.Member("kind")?.Value is not { Type: JsonTokenType.String, Text: "chest" or "cloud" }
                || prop.Member("x") is null || prop.Member("z") is null) continue;
            if (prop.Member("facing") is { Value: { Type: JsonTokenType.String, Text: { } side } facing } facingMember
                && Turns.TryGetValue(side, out var turn))
            {
                edits.Rename(facingMember, "turn");
                edits.Replace(facing, turn.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            if (prop.Member("y") is { Value: { Type: JsonTokenType.Number, Integer: { } course } y } yMember)
            {
                edits.Rename(yMember, "height");
                edits.Replace(y, $$"""{"at":{{course}}}""");
            }
        }
    }
}
