using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Geom;

namespace PgmStudio.Render.Eye;

/// <summary>How an item lies in a hand, as the pack's model states it for the third person.</summary>
/// <param name="Texture">A flat item's picture under the item folder, else null.</param>
/// <param name="Rotation">Degrees by axis: z turns first, then x, y.</param>
/// <param name="Translation">The shift in sixteenths of a block.</param>
/// <param name="Scale">The size along each axis.</param>
/// <param name="InHand">Whether the model states how it lies in a hand.</param>
public sealed record ItemModel(string? Texture, Vec3 Rotation, Vec3 Translation, Vec3 Scale, bool InHand = true)
{
    private const string Prefix = "items/";

    private const double Reach = 24, Largest = 4;

    /// <summary>The model of one file, or null for one that cannot be read.</summary>
    public static ItemModel? Read(byte[] json)
    {
        try
        {
            var model = JsonNode.Parse(json);
            var texture = model?["textures"]?["layer0"]?.GetValue<string>();
            var hand = model?["display"]?["thirdperson"];
            return new(texture is null ? null : texture.StartsWith(Prefix, StringComparison.Ordinal) ? texture[Prefix.Length..] : texture,
                Three(hand?["rotation"], 0, double.MaxValue), Three(hand?["translation"], 0, Reach), Three(hand?["scale"], 1, Largest),
                hand is not null);
        }
        catch (Exception fault) when (fault is JsonException or InvalidOperationException or FormatException) { return null; }
    }

    private static Vec3 Three(JsonNode? stated, double absent, double most)
    {
        double At(int index) => Math.Clamp(stated?[index]?.GetValue<double>() ?? absent, -most, most);
        return new(At(0), At(1), At(2));
    }
}
