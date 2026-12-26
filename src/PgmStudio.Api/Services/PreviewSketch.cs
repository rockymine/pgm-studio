using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>A posted sketch as a preview builds it: its own layers, or flat grass laid round its props.</summary>
internal static class PreviewSketch
{
    /// <summary>Blocks of grass past the things that stand on it.</summary>
    private const int Past = 8;

    private const int Thick = 4;

    /// <summary>The layout document to build. Without layers it gets the ground, and each prop loses its
    /// <c>height</c> and <c>layer</c>.</summary>
    public static string Of(string posted)
    {
        var root = JsonNode.Parse(posted) as JsonObject ?? throw new JsonException("the body is not an object");
        if (root["layers"] is null) Grounded(root);
        return root.ToJsonString();
    }

    private static void Grounded(JsonObject root)
    {
        var dressing = root["dressing"];
        var props = dressing is null ? [] : DressingJson.Deserialize(dressing.ToJsonString()).Props;
        var reach = ColumnRect.Around(props.SelectMany(Corners).DefaultIfEmpty(new Column(0, 0))).Grown(Past);
        foreach (var prop in (dressing?["props"] as JsonArray ?? []).OfType<JsonObject>())
        {
            prop.Remove("height");
            prop.Remove("layer");
        }

        root["layers"] = new JsonArray(new JsonObject
        {
            ["id"] = "ground", ["name"] = "Ground", ["base_y"] = 0,
            ["layout"] = new JsonObject
            {
                ["shapes"] = new JsonArray(new JsonObject
                {
                    ["id"] = "ground", ["type"] = "rectangle", ["height"] = Thick,
                    ["min_x"] = reach.MinX, ["min_z"] = reach.MinZ, ["max_x"] = reach.MaxX, ["max_z"] = reach.MaxZ,
                }),
            },
        });
        if (root["themes"] is null)
        {
            root["themes"] = new JsonObject
            {
                ["grass"] = new JsonObject
                {
                    ["surface"] = new JsonObject { ["material"] = Solid(2), ["depth"] = 1 },
                    ["rim"] = new JsonObject { ["material"] = Solid(2), ["depth"] = 1 },
                    ["wall"] = Solid(3), ["fill"] = Solid(3),
                },
            };
            root["mapTheme"] = "grass";
        }
    }

    private static JsonObject Solid(int id) => new() { ["kind"] = "solid", ["id"] = id };

    /// <summary>The columns at the edges of what a prop may cover.</summary>
    private static IEnumerable<Column> Corners(PlacedProp prop)
    {
        switch (prop)
        {
            case HouseProp house:
                return house.Wings.SelectMany(wing => wing.Corners).Select(at => Column.CellHolding(at[0], at[1], 1));
            case FloraProp { Outline: { } outline }:
                return Edges(outline);
            case FluidProp { Outline: { } outline }:
                return Edges(outline);
            case IPointPlacement point:
                var far = prop switch
                {
                    RecipeProp stated => stated.Style.Blocks.Select(row => Math.Max(Math.Abs(row.At.X), Math.Abs(row.At.Z))).DefaultIfEmpty(0).Max(),
                    TreeProp tree => (int)Math.Ceiling(tree.Style.Reach / 2),
                    BoulderProp boulder => (int)Math.Ceiling(boulder.Style.Reach * 2.5),
                    _ => 1,
                };
                return [new Column(point.X - far, point.Z - far), new Column(point.X + far, point.Z + far)];
            default:
                return [];
        }
    }

    private static IEnumerable<Column> Edges(StatedOutline outline) =>
        OutlineReader.ShapeOf(outline) is { } drawn
            ? (drawn.Outline.Count > 0 ? drawn.Outline : drawn.Points).Select(at => Column.CellHolding(at[0], at[1], 1))
            : [];
}
