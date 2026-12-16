using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Sketch;

/// <summary>
/// The ground's build cut short: a layout read as though it stopped after one stage of its ground history, which
/// is how the ground at that stage is asked for. The cut is made on the document, so every read of the cut
/// layout (the columns, the contours, the built world) shapes and caches exactly as it does for any other
/// layout.
/// </summary>
public static class SketchSteps
{
    /// <summary>The layout stopped after <paramref name="stage"/>, a name of
    /// <see cref="SketchRasterizer.GroundHistory"/>. Stopped at a modifier, it keeps the modifier list through
    /// that one. Stopped at <c>shapes</c> or a standing shape, it keeps no modifier, and every standing shape
    /// that settles later keeps only what it lays before it settles: its outline, one course thick at its floor,
    /// as an ordinary shape. Stopped before an enclosure's first part, the enclosure's shapes are the
    /// <c>add</c> they are laid as until then; stopped at one of its parts, its first shape states that part as
    /// its <c>through</c>. Stopped before the last of the ground's fixes, it states how many run as its <c>fixes</c>.
    /// A name the history does not hold throws.</summary>
    public static string Through(string layoutJson, string stage)
    {
        var state = SketchLayout.Stated(layoutJson);
        if (SketchRasterizer.CutAfter(state, stage) is not { } cut)
            throw new ArgumentException($"the ground has no stage named '{stage}'", nameof(stage));
        if (JsonNode.Parse(layoutJson) is not JsonObject document) return layoutJson;
        if (cut.Fixed < GroundFixes.Count) document["fixes"] = cut.Fixed;

        var layers = state?.Layers ?? [];
        JsonObject? Stated(string id)
        {
            for (var at = 0; at < layers.Count; at++)
                if ((layers[at].Layout?.Shapes ?? []).FindIndex(shape => shape.Id == id) is >= 0 and var order)
                    return document["layers"]?[at]?["layout"]?["shapes"]?[order] as JsonObject;
            return null;
        }
        var parts = cut.Enclosed;
        foreach (var enclosure in SketchRasterizer.DrawnEnclosures(state))
        {
            var laid = enclosure.Laid;
            if (parts >= laid.Count) { parts -= laid.Count; continue; }
            if (parts > 0 && Stated(enclosure.Id) is { } first) first["through"] = laid[parts - 1];
            else
                foreach (var id in enclosure.Shapes)
                    if (Stated(id) is { } shape) shape["operation"] = ShapeOperations.Add;
            parts = 0;
        }

        if (document["modifiers"] is JsonArray modifiers)
            while (modifiers.Count > cut.Modifiers) modifiers.RemoveAt(modifiers.Count - 1);
        if (cut.Modifiers > 0 || cut.Enclosed > 0) return document.ToJsonString();

        var standing = 0;
        for (var at = 0; at < layers.Count; at++)
        {
            var shapes = layers[at].Layout?.Shapes ?? [];
            var stated = document["layers"]?[at]?["layout"]?["shapes"] as JsonArray;
            foreach (var order in SketchRasterizer.SettleOrder(shapes))
            {
                if (++standing <= cut.Stood) continue;
                if (stated?[order] is not JsonObject shape) continue;
                foreach (var word in SettlingWords) shape.Remove(word);
                shape["height"] = 1;
            }
        }
        return document.ToJsonString();
    }

    /// <summary>What a standing shape states about how it settles: the word, the heights its top is read from
    /// the frames it is lofted through, the sides it lofts, the points its mesh is laid through and the skirt it
    /// eases in over.</summary>
    private static readonly string[] SettlingWords = ["height_mode", "anchor_heights", "frames", "sides", "points", "skirt"];

    /// <summary>The layout keeping its first <paramref name="steps"/> modifiers that are not switched off, and
    /// every modifier standing before the last of them. Zero keeps none: the ground the shapes alone build. A
    /// document with fewer modifiers than that comes back as it was.</summary>
    public static string Through(string layoutJson, int steps)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(layoutJson); }
        catch (JsonException) { return layoutJson; }
        if (root is not JsonObject document || document["modifiers"] is not JsonArray modifiers) return layoutJson;

        var kept = 0;
        for (var at = 0; at < modifiers.Count; at++)
        {
            if (modifiers[at] is JsonObject modifier && modifier["off"]?.GetValueKind() == JsonValueKind.True) continue;
            if (kept == steps)
            {
                while (modifiers.Count > at) modifiers.RemoveAt(at);
                return document.ToJsonString();
            }
            kept++;
        }
        return layoutJson;
    }
}
