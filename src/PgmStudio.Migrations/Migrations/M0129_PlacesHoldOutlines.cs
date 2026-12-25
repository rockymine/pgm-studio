using System.Globalization;
using System.Text.Json;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored place holds its shape and points as an <c>outline</c>, and states the 2 blocks its point or line reached as a number.</summary>
[Migration(129, "Places hold outlines")]
public sealed class M0129_PlacesHoldOutlines : Migration
{
    private const string Reach = "2";

    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"places\"", CarryPlaces));

    public override void Down() { }

    internal static void CarryPlaces(JsonSpan document, JsonEdits edits)
    {
        if (document.Member("places")?.Value is not { IsArray: true } places) return;
        foreach (var place in places.Items)
            if (place.Member("shape") is { Value.Text: { } word } shape && place.Member("points") is { Value.IsArray: true } points)
                Carry(place, shape, word, points, edits);
    }

    private static void Carry(JsonSpan place, JsonMember shape, string word, JsonMember points, JsonEdits edits)
    {
        if (word == "rectangle")
        {
            if (Box(points.Value) is not { } box) return;
            edits.Insert(points.Start, $"\"outline\":{box}");
            edits.Cut(points.Start, points.Value.End);
        }
        else
        {
            edits.Insert(points.Start, $"\"outline\":{{\"type\":\"{word}\",");
            edits.Rename(points, "vertices");
            edits.Insert(points.Value.End, word == "polyline" ? $",\"radius\":{Reach}}}" : word == "point" ? $"}},\"reach\":{Reach}" : "}");
        }
        edits.Remove(place, shape);
    }

    private static string? Box(JsonSpan corners)
    {
        if (corners.Items is not [{ Items: [{ Number: { } x1 }, { Number: { } z1 }, ..] }, { Items: [{ Number: { } x2 }, { Number: { } z2 }, ..] }]) return null;
        string Edge(string name, double value) => $"\"{name}\":{value.ToString("R", CultureInfo.InvariantCulture)}";
        return $"{{\"type\":\"rectangle\",{Edge("min_x", Math.Min(x1, x2))},{Edge("min_z", Math.Min(z1, z2))},"
            + $"{Edge("max_x", Math.Max(x1, x2))},{Edge("max_z", Math.Max(z1, z2))}}}";
    }
}
