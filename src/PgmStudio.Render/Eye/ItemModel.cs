using System.Text.Json;
using System.Text.Json.Nodes;

namespace PgmStudio.Render.Eye;

/// <summary>What a flat item shows and how large the pack's model says it is in a hand.</summary>
/// <param name="Texture">The picture's name under the item folder.</param>
/// <param name="Scale">Its edge in blocks.</param>
public sealed record ItemModel(string Texture, double Scale)
{
    private const string Prefix = "items/";

    /// <summary>The model of one file, or null for one that is no flat item.</summary>
    public static ItemModel? Read(byte[] json)
    {
        try
        {
            var model = JsonNode.Parse(json);
            if (model?["textures"]?["layer0"]?.GetValue<string>() is not { } texture) return null;
            var scale = model["display"]?["thirdperson"]?["scale"]?[0]?.GetValue<double>() ?? 0.375;
            return new(texture.StartsWith(Prefix, StringComparison.Ordinal) ? texture[Prefix.Length..] : texture, scale);
        }
        catch (Exception fault) when (fault is JsonException or InvalidOperationException or FormatException) { return null; }
    }
}
