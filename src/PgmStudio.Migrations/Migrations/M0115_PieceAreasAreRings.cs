using System.Text.Json;
using System.Text.Json.Nodes;
using FluentMigrator;

namespace PgmStudio.Migrations.Migrations;

/// <summary>Every stored build area and water lane restates its rectangle as the ring of its four corners.</summary>
[Migration(115, "Build areas and water lanes are rings of corners")]
public sealed class M0115_PieceAreasAreRings : Migration
{
    private static readonly string[] Bounds = ["minX", "minZ", "maxX", "maxZ"];

    public override void Up() =>
        Execute.WithConnection((conn, tx) => StoredJson.Rewrite(conn, tx, "\"minX\"", CarryAreas));

    public override void Down() { }

    internal static void CarryAreas(JsonSpan document, JsonEdits edits)
    {
        foreach (var holder in document.Objects())
        {
            if (Named(holder, "build") is { IsObject: true } build && Named(build, "areas") is { IsArray: true } areas)
                foreach (var area in areas.Items) Carry(area, edits);
            if (Named(holder, "waterLanes") is { IsObject: true } lanes && Named(lanes, "rects") is { IsArray: true } rects)
                foreach (var lane in rects.Items) Carry(lane, edits);
        }
    }

    private static JsonSpan? Named(JsonSpan holder, string name) =>
        holder.Members.FirstOrDefault(member => string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase))?.Value;

    private static void Carry(JsonSpan area, JsonEdits edits)
    {
        if (!area.IsObject || Bounds.Any(name => Named(area, name) is null)) return;
        var bounds = Bounds.Select(name => Named(area, name)!.Integer).ToArray();
        if (bounds.Any(bound => bound is null))
            throw new InvalidOperationException("a stored build area or water lane states a bound off the block grid");
        var (minX, minZ, maxX, maxZ) = (bounds[0]!.Value, bounds[1]!.Value, bounds[2]!.Value, bounds[3]!.Value);

        var carried = new JsonObject
        {
            ["points"] = new JsonArray(Corner(minX, minZ), Corner(maxX, minZ), Corner(maxX, maxZ), Corner(minX, maxZ)),
        };
        foreach (var member in area.Members)
        {
            if (Bounds.Contains(member.Name, StringComparer.OrdinalIgnoreCase)) continue;
            carried[member.Name] = member.Name.ToLowerInvariant() switch
            {
                "id" when member.Value.Text is { } id => id,
                "stampsoff" when member.Value.IsArray && member.Value.Items.All(item => item.Text is not null) =>
                    new JsonArray([.. member.Value.Items.Select(item => (JsonNode?)item.Text)]),
                "stampsoff" when member.Value.Type == JsonTokenType.Null => null,
                _ => throw new InvalidOperationException($"a stored build area or water lane states '{member.Name}', which this carries no rule for"),
            };
        }
        edits.Insert(area.Start, carried.ToJsonString());
        edits.Cut(area.Start, area.End);
    }

    private static JsonArray Corner(long x, long z) => new(x, z);
}
