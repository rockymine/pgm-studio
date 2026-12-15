using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored place restates its shape in the sketch's words: <c>rectangle</c>, <c>polygon</c> and <c>polyline</c>.</summary>
[Migration(111, "Places speak the sketch's shape words")]
public sealed class M0111_PlacesSpeakSketchWords : Migration
{
    private static readonly Dictionary<string, string> Words = new(StringComparer.Ordinal)
    {
        ["box"] = "rectangle",
        ["ring"] = "polygon",
        ["line"] = "polyline",
    };

    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"places\"", CarryPlaces));

    public override void Down() { }

    internal static void CarryPlaces(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
            if (holder.Member("places")?.Value is { IsArray: true } places)
                foreach (var place in places.Items)
                    if (place.IsObject && place.Member("points") is not null
                        && place.Member("shape")?.Value is { Type: JsonTokenType.String, Text: { } word } shape
                        && Words.TryGetValue(word, out var sketchWord))
                        edits.Restate(shape, sketchWord);
    }
}
