using System.Text.Json.Nodes;

namespace PgmStudio.Pgm;

/// <summary>Merges a JSON object onto a document another path produced.</summary>
public static class DocumentOverlay
{
    /// <summary>The base document, with <paramref name="overlayJson"/> merged onto it. Both must parse as
    /// JSON objects — a document is always an object at its root, and an overlay that is not one has
    /// nothing to address into it.</summary>
    public static string Merge(string targetJson, string overlayJson)
    {
        var target = JsonNode.Parse(targetJson) as JsonObject
            ?? throw new ArgumentException("the base document is not a JSON object");
        var overlay = JsonNode.Parse(overlayJson) as JsonObject
            ?? throw new ArgumentException("the overlay is not a JSON object");
        MergeInto(target, overlay);
        return target.ToJsonString();
    }

    private static void MergeInto(JsonObject target, JsonObject overlay)
    {
        foreach (var (key, overlayValue) in overlay)
        {
            if (overlayValue is null) { target[key] = null; continue; }

            if (target[key] is JsonObject targetChild && overlayValue is JsonObject overlayChild)
                MergeInto(targetChild, overlayChild);
            else if (target[key] is JsonArray targetItems && overlayValue is JsonArray overlayItems)
                foreach (var item in overlayItems) targetItems.Add(item?.DeepClone());
            else
                target[key] = overlayValue.DeepClone();
        }
    }
}
