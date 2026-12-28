using System.Data;
using System.Text.Json.Nodes;
using static PgmStudio.Migrations.OldHouseLibrary;

namespace PgmStudio.Migrations;

/// <summary>The themes of the library as migration 158 left them.</summary>
internal static class OldThemeLibrary
{
    /// <summary>Every theme of the library, as the four parts its rows made.</summary>
    internal static List<ThemeDocuments.Old> Read(IDbConnection conn, IDbTransaction tx)
    {
        var patterns = Rows(conn, tx, "SELECT id, params_json FROM style").ToDictionary(Id, row => Parsed(Text(row, "params_json")));
        var parts = Rows(conn, tx, "SELECT * FROM theme_bucket").ToLookup(row => (long)Number(row, "theme_id"));
        return [.. Rows(conn, tx, "SELECT * FROM theme ORDER BY id").Select(row => new ThemeDocuments.Old(Id(row), Text(row, "name") ?? "", Theme(row)))];

        JsonNode? Material(Dictionary<string, object?> part) =>
            part["block_id"] is not null ? new JsonObject { ["kind"] = Number(part, "block_laid") != 0 ? "laidLog" : "solid", ["id"] = Number(part, "block_id"), ["data"] = Number(part, "block_data") }
            : part["style_id"] is not null && patterns.TryGetValue(Number(part, "style_id"), out var pattern) ? pattern?.DeepClone() : null;

        JsonObject Theme(Dictionary<string, object?> row)
        {
            var theme = new JsonObject
            {
                ["bedrock"] = new JsonObject { ["relative"] = Number(row, "bedrock_relative") != 0, ["value"] = Number(row, "bedrock_value") },
                ["rimEdges"] = Text(row, "rim_edges"), ["wallOnTerrainFaces"] = Number(row, "wall_on_terrain_faces") != 0,
            };
            foreach (var part in parts[Id(row)])
                if (Text(part, "bucket") is ("rim" or "surface") and var top)
                    theme[top] = new JsonObject { ["material"] = Material(part), ["depth"] = Number(part, "depth"), ["enabled"] = Number(part, "enabled") != 0, ["soil"] = Parsed(Text(part, "soil")) };
                else
                {
                    theme[Text(part, "bucket") ?? ""] = Material(part);
                    if (Text(part, "bucket") == "wall") theme["wallEnabled"] = Number(part, "enabled") != 0;
                }
            return theme;
        }
    }
}
