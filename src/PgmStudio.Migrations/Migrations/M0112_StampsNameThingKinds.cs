using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored stamp id names its kind in the one thing kind set's spelling: <c>woolRoom</c>, <c>ironCube</c>, <c>redstoneLine</c>.</summary>
[Migration(112, "Stamps name their thing kinds")]
public sealed class M0112_StampsNameThingKinds : Migration
{
    private static readonly Dictionary<string, string> Words = new(StringComparer.Ordinal)
    {
        ["wool"] = "woolRoom",
        ["ironcube"] = "ironCube",
        ["redstoneline"] = "redstoneLine",
        ["controlpoint"] = "controlPoint",
        ["flagpost"] = "flagPost",
        ["woolmonument"] = "woolMonument",
    };

    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"stamp\"", CarryStamps));

    public override void Down() { }

    internal static void CarryStamps(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
            if (holder.Member("stamp")?.Value is { IsObject: true } stamp
                && stamp.Member("unit") is not null
                && stamp.Member("kind")?.Value is { Type: JsonTokenType.String, Text: { } word } kind
                && Words.TryGetValue(word, out var thingKind))
                edits.Restate(kind, thingKind);
    }
}
