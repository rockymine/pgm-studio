using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>
/// A side is stated by its compass word, <c>north</c>, <c>south</c>, <c>west</c> or <c>east</c>, wherever it is
/// stored. Every stored document (<see cref="StoredJson"/>) restates the side words of a door's <c>edge</c>, a
/// chest's or a prop's <c>facing</c>, a building's <c>front</c> and <c>doorEdge</c>, and a room's <c>doors</c>
/// list, and the porch edge columns of the room and porch styles follow. Forward-only.
/// </summary>
[Migration(109, "Sides are compass words")]
public sealed class M0109_SidesAreCompassWords : Migration
{
    private static readonly string[] Holders = ["edge", "facing", "front", "doorEdge"];

    private static readonly Dictionary<string, string> Compass = new(StringComparer.Ordinal)
    {
        ["-z"] = "north", ["negZ"] = "north",
        ["+z"] = "south", ["posZ"] = "south",
        ["-x"] = "west", ["negX"] = "west",
        ["+x"] = "east", ["posX"] = "east",
    };

    public override void Up()
    {
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"", CarrySides));
        foreach (var (table, column) in new[] { ("room_style", "porch_edge"), ("porch_style", "edge") })
            foreach (var (old, word) in Compass)
                Execute.Sql($"UPDATE {table} SET {column} = '{word}' WHERE {column} = '{old}'");
    }

    public override void Down() { }

    internal static void CarrySides(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
            foreach (var member in holder.Members)
            {
                if (Holders.Contains(member.Name)) Restate(member.Value, edits);
                else if (member.Name == "doors" && member.Value.IsArray)
                    foreach (var item in member.Value.Items) Restate(item, edits);
            }
    }

    private static void Restate(JsonSpan value, JsonEdits edits)
    {
        if (value.Type == JsonTokenType.String && value.Text is { } text && Compass.TryGetValue(text, out var word))
            edits.Restate(value, word);
    }
}
