using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>A posted sketch as a preview builds it: its own layers, or flat grass laid round its pieces.</summary>
internal static class PreviewSketch
{
    private const int Past = 8;

    private const int Thick = 4, DeepestGround = 64;

    /// <summary>The most blocks the grass laid here may span in either direction.</summary>
    public const int Widest = 256;

    /// <summary>Whether the posted body states layers of its own.</summary>
    public static bool StatesLayers(string posted) => JsonNode.Parse(posted) is JsonObject root && root["layers"] is not null;

    /// <summary>The layout to build, with ground where it states no layers, and what was left out.</summary>
    public static (string Layout, ColumnRect? Grass, IReadOnlyList<Finding> LeftOut) Of(string posted)
    {
        var root = JsonNode.Parse(posted) as JsonObject ?? throw new JsonException("the body is not an object");
        var leftOut = new List<Finding>();
        ColumnRect? grass = root["layers"] is null ? Grounded(root, leftOut) : null;
        return (root.ToJsonString(), grass, leftOut);
    }

    private static ColumnRect Grounded(JsonObject root, List<Finding> leftOut)
    {
        var dressing = root["dressing"];
        var pieces = dressing is null ? [] : DressingJson.Deserialize(dressing.ToJsonString()).Pieces;
        var reach = ColumnRect.Around(pieces.Where(piece => piece is not ObjectPiece { Replaces: true }).SelectMany(Corners).DefaultIfEmpty(new Column(0, 0))).Grown(Past);
        foreach (var piece in (dressing?["pieces"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var lost = new List<string>();
            if (piece["kind"]?.GetValue<string>() != PieceKinds.Cloud && piece.Remove("height")) lost.Add("height");
            if (piece.Remove("layer")) lost.Add("layer");
            if (lost.Count == 0) continue;
            var id = piece["id"]?.GetValue<string>() ?? "";
            leftOut.Add(new Finding(RequestRules.Unread,
                $"piece '{id}' is drawn without its {string.Join(" and ", lost.Select(word => $"`{word}`"))}, since a "
                + "preview without `layers` lays its own ground, and a body with `layers` keeps it",
                Severity.Complaint, Field: $"dressing.pieces.{lost[0]}", Subjects: [id]));
        }

        var deepest = pieces.OfType<FluidPiece>().Select(fluid => (int)Math.Ceiling(fluid.Depth) + 1).DefaultIfEmpty(Thick).Max();
        var thick = Math.Clamp(deepest, Thick, DeepestGround);

        root["layers"] = new JsonArray(new JsonObject
        {
            ["id"] = "ground", ["name"] = "Ground", ["base_y"] = 0,
            ["layout"] = new JsonObject
            {
                ["shapes"] = new JsonArray(new JsonObject
                {
                    ["id"] = "ground", ["type"] = "rectangle", ["height"] = thick,
                    ["min_x"] = reach.MinX, ["min_z"] = reach.MinZ, ["max_x"] = reach.MaxX, ["max_z"] = reach.MaxZ,
                }),
            },
        });
        if (root["themes"] is null)
        {
            root["themes"] = new JsonObject
            {
                ["grass"] = JsonNode.Parse(DressingPreview.GrassTheme),
            };
            root["mapTheme"] = "grass";
        }
        return reach;
    }

    private static IEnumerable<Column> Corners(PlacedPiece piece)
    {
        switch (piece)
        {
            case HousePiece { Blocks: null } house:
                return house.Wings.SelectMany(wing => wing.Corners).Select(at => Column.CellHolding(at[0], at[1], 1));
            case FluidPiece { Outline: { } outline }:
                return Edges(outline);
            case IPointPlacement point:
                var far = piece switch
                {
                    RecipedPiece { Blocks: { } blocks } => blocks.Blocks.Select(row => Math.Max(Math.Abs(row.At.X), Math.Abs(row.At.Z))).DefaultIfEmpty(0).Max(),
                    TreePiece tree => (int)Math.Ceiling(tree.Style.Reach / 2),
                    BoulderPiece boulder => (int)Math.Ceiling(boulder.Style.Reach * 2.5),
                    _ => 1,
                };
                var at = new Column(point.X, point.Z);
                return [at.Shifted(-far, -far), at.Shifted(far, far)];
            default:
                return [];
        }
    }

    private static IEnumerable<Column> Edges(StatedOutline outline) =>
        OutlineReader.ShapeOf(outline) is { } drawn
            ? (drawn.Outline.Count > 0 ? drawn.Outline : drawn.Points).Select(at => Column.CellHolding(at[0], at[1], 1))
            : [];
}
