using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Reads the text of a layout for a caller that holds no more of it than the text.</summary>
public static class LayoutText
{
    /// <summary>The id of the layer that holds the ground.</summary>
    public const string GroundId = "ground";

    /// <summary>What keeps a body from being read as a layout, or null; its fields are named under <paramref name="member"/>.</summary>
    public static Finding? Unreadable(string json, string member = "") =>
        DocumentBinding.Unbindable(member, json, body => SketchLayout.Parse(body));

    /// <summary>The layers of a layout in draw order, each with an id, and none where the text states no layout.</summary>
    public static IReadOnlyList<SketchLayer> Layers(string? json) =>
        json is null ? [] : SketchLayout.Stack(SketchLayout.Stated(json));

    /// <summary>The shape with the id <paramref name="shapeId"/>, on whichever layer it is drawn, or null.</summary>
    public static SketchShape? Shape(string? json, string shapeId) =>
        Layers(json).SelectMany(layer => layer.Shapes).FirstOrDefault(shape => shape.Id == shapeId);

    /// <summary>The course the ground of each layer starts at, by the layer's id.</summary>
    public static IReadOnlyDictionary<string, int> Floors(string? json) =>
        Layers(json).GroupBy(layer => layer.Id!).ToDictionary(layers => layers.Key, layers => (int)layers.First().BaseY);

    /// <summary>The biome field a layout states, as text, or null.</summary>
    public static string? Biome(string? json) => json is null ? null : SketchLayout.Stated(json)?.Biome?.GetRawText();

    /// <summary>The symmetry a layout's tree states, none where it states none.</summary>
    public static Fold Symmetry(JsonObject layout) => layout["symmetry"].Deserialize<Fold>(SketchLayout.Json) ?? Fold.None;

    /// <summary>A layout of one ground layer holding <paramref name="shapes"/> in <paramref name="groups"/>.</summary>
    public static string Ground(List<SketchShape> shapes, List<SketchGroup> groups) =>
        new SketchLayout { Layers = [SketchLayer.Ground(shapes, groups)] }.ToJson();

    /// <summary>A layout of one empty ground layer, framed about the origin where a width is stated.</summary>
    public static string Blank(double? width, double depth)
    {
        double hx = (width ?? 0) / 2, hz = depth / 2;
        return JsonSerializer.Serialize(new SketchLayout
        {
            Setup = width is null ? null : new SketchSetup
            {
                Bbox = new SketchBbox { MinX = -hx, MaxX = hx, MinZ = -hz, MaxZ = hz },
            },
            Layers = [SketchLayer.Ground()],
        }, SketchLayout.Sparse);
    }
}
