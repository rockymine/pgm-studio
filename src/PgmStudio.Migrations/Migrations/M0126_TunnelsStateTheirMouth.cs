using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored tunnel that states no mouth states the 4 blocks it was built with.</summary>
[Migration(126, "Tunnels state their mouth")]
public sealed class M0126_TunnelsStateTheirMouth : Migration
{
    public override void Up() => Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"tunnel\"", StateMouths));

    public override void Down() { }

    internal static void StateMouths(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            if (holder.Member("op")?.Value is not { Text: "tunnel" } op) continue;
            if (holder.Member("mouth") is not { } mouth) edits.Insert(op.Start + op.Length, ",\"mouth\":4");
            else if (mouth.Value.Type == JsonTokenType.Null) edits.Replace(mouth.Value, "4");
        }
    }
}
