using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// An intent's structures state the layer each stands on, where the structures stated one for all of them. A
/// stored <c>structures.layer</c> naming a layer is written onto every redstone line, iron cube, wall and chest
/// that names none, and the board-wide member is taken out; one stating <c>null</c> is taken out alone. Carried
/// in every stored document (<see cref="StoredJson"/>). Forward-only.
/// </summary>
[Migration(103, "Each structure states the layer it stands on")]
public sealed class M0103_StructuresStateTheirLayer : Migration
{
    private static readonly string[] Lists = ["redstoneLines", "ironCubes", "walls", "chests"];

    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"structures\"", CarryLayer));

    public override void Down() { }

    internal static void CarryLayer(JsonSpan document, JsonEdits edits)
    {
        foreach (var intent in document.Objects())
        {
            if (intent.Member("structures") is not { Value.IsObject: true } stated
                || stated.Value.Member("layer") is not { } layer) continue;
            var structures = stated.Value;
            edits.Remove(structures, layer);
            if (layer.Value.Type != JsonTokenType.String) continue;
            var named = $"\"layer\":{JsonSerializer.Serialize(layer.Value.Text)}";
            foreach (var list in Lists)
                if (structures.Member(list) is { Value.IsArray: true } entries)
                    foreach (var entry in entries.Value.Items.Where(item => item.IsObject && item.Member("layer") is null))
                        edits.Insert(entry.Start + 1, entry.Members.Count == 0 ? named : named + ",");
        }
    }
}
