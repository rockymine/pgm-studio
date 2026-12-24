using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Reading;

namespace PgmStudio.Build.Painting;

/// <summary>
/// Serialization for a terrain-paint theme. The theme JSON <b>is</b>
/// the record graph round-tripped: the depth/toggle knobs plus one material per bucket, each material tagged
/// with its <c>kind</c> discriminator so a pattern — or a team tint nested inside one — serializes without loss.
/// This closes the material model: it is the data a shape's theme or the map default carries, and the
/// shape the theme editor reads and writes.
/// </summary>
public static class TerrainThemeJson
{
    /// <summary>Canonical options: camelCase names, compact. The <c>kind</c> discriminator comes from the
    /// polymorphism attributes on <see cref="TerrainMaterial"/>, and
    /// <see cref="JsonSerializerOptions.AllowOutOfOrderMetadataProperties"/> reads it wherever it falls in the
    /// object rather than only as the first key — a discriminator's position is a serialization detail, and
    /// key order carries no meaning in JSON, so any tool that reorders a document must not change what it
    /// says.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        AllowOutOfOrderMetadataProperties = true,
    };

    public static string Serialize(TerrainTheme theme) => JsonSerializer.Serialize(theme, Options);

    /// <summary>Reads a theme, carrying an older document forward.</summary>
    public static TerrainTheme Deserialize(string json) => Deserialize(json, out _);

    /// <summary>Reads a theme, and the fields of its document that went unread.</summary>
    public static TerrainTheme Deserialize(string json, out IReadOnlyList<string> unread)
    {
        var node = Upgraded(json);
        if (node is not JsonObject buckets) throw new DocumentFault("", "is not a palette");
        foreach (var field in (string[])["wall", "fill"])
            if (buckets[field] is JsonObject band && band["kind"] is null && band["material"] is not null)
                throw new DocumentFault(field, "is a band with a `material`, and takes the material alone");
        var theme = Materialized(Read<TerrainTheme>(node));
        unread = DocumentShape.Unread(node, theme);
        return theme;
    }

    private static TerrainTheme Materialized(TerrainTheme theme)
    {
        var plain = TerrainTheme.Default;
        if (theme.Rim is { Enabled: false, Material: null } rim) theme = theme with { Rim = rim with { Material = plain.Rim.Material } };
        if (theme.Surface is { Enabled: false, Material: null } surface)
            theme = theme with { Surface = surface with { Material = plain.Surface.Material } };
        if (theme is { WallEnabled: false, Wall: null }) theme = theme with { Wall = plain.Wall };
        foreach (var (field, missing) in (ReadOnlySpan<(string, bool)>)
                 [("rim", theme.Rim?.Material is null), ("surface", theme.Surface?.Material is null),
                  ("wall", theme.Wall is null), ("fill", theme.Fill is null)])
            if (missing)
                throw new PgmStudio.Vocabulary.DocumentFault(field, "names no material");
        return theme;
    }

    private static JsonNode Upgraded(string json)
    {
        // A document that is absent reads the same way to an author as one that is empty, and both are the
        // "will not parse" case docs/refusals.md describes. JsonNode.Parse raises ArgumentNullException on a
        // null string rather than a JsonException, which is the one type every caller's catch does not name,
        // so the fault escaped the gate above as a stack trace instead of arriving as a finding.
        if (string.IsNullOrWhiteSpace(json)) throw new JsonException("is empty");
        var node = JsonNode.Parse(json) ?? throw new JsonException("is null");
        // `closed` is a theme-level knob, so it is answered here rather than inside the material walk — a
        // material that happened to carry the word would otherwise grow a rim mode that means nothing to it.
        if (node is JsonObject root && root["closed"] is JsonValue closed && root["rimEdges"] is null)
            root["rimEdges"] = closed.TryGetValue<bool>(out var wasClosed) && wasClosed ? "boundary" : "drop";
        Upgrade(node);
        return node;
    }

    /// <summary>Rewrites a stored theme onto the current model, in place, painting what it painted before.</summary>
    internal static void Upgrade(JsonNode? node, string path = "")
    {
        if (node is JsonArray array)
        {
            for (var at = 0; at < array.Count; at++) Upgrade(array[at], $"{path}[{at}]");
            return;
        }
        if (node is not JsonObject obj) return;

        if (obj["kind"] is JsonValue kind && kind.TryGetValue<string>(out var k) && k == "voronoi"
            && obj["bands"] is null)
        {
            var bands = new JsonArray();
            int rimWidth = obj["rimWidth"] is JsonValue w && w.TryGetValue<int>(out var rw) ? rw : 0;
            if (rimWidth > 0 && obj["rim"] is JsonObject rim)
                bands.Add(new JsonObject { ["material"] = rim.DeepClone(), ["depth"] = rimWidth });
            if (obj["palette"] is JsonArray palette && palette.Count > 0 && palette[0] is { } fill)
                bands.Add(new JsonObject { ["material"] = fill.DeepClone(), ["depth"] = 1 });
            if (bands.Count > 0) obj["bands"] = bands;
            obj.Remove("palette"); obj.Remove("rim"); obj.Remove("rimWidth");
        }

        BlockNaming.Resolve(obj, path);
        foreach (var (name, child) in obj.ToList()) Upgrade(child, path.Length == 0 ? name : $"{path}.{name}");
    }

    /// <summary>A stored list of bands as the stack it is now, reading each band's thickness from the key
    /// that list spelled it with. Such a list owned its whole space, so the stack holds.</summary>
    internal static JsonObject Stacked(JsonArray bands, string thickness)
    {
        var carried = new JsonArray();
        foreach (var band in bands.OfType<JsonObject>())
            carried.Add(new JsonObject
            {
                ["material"] = band["material"]?.DeepClone(),
                ["thickness"] = band[thickness]?.DeepClone() ?? 1,
            });
        return new JsonObject { ["bands"] = carried, ["ending"] = BandEndings.Hold };
    }

    public static string Serialize(TerrainMaterial material) => JsonSerializer.Serialize(material, Options);

    /// <summary>Read one material. A material is polymorphic on <c>kind</c>, and a kind that is missing or not
    /// one of the names raises <see cref="NotSupportedException"/> rather than a <see cref="JsonException"/> —
    /// a difference in how System.Text.Json reports it, not in what went wrong, so it is carried across here.
    /// Without this a misspelled <c>kind</c> left the gate above as a stack trace while a misspelled field name
    /// was accepted in silence, which is the wrong way round.</summary>
    public static TerrainMaterial DeserializeMaterial(string json) => Read<TerrainMaterial>(Upgraded(json));

    /// <summary>Reads a biome field.</summary>
    public static BiomeField DeserializeBiome(string json) => DeserializeBiome(json, out _);

    /// <summary>Reads a biome field, and the fields of its document that went unread.</summary>
    public static BiomeField DeserializeBiome(string json, out IReadOnlyList<string> unread)
    {
        if (JsonNode.Parse(json) is not JsonObject node)
            throw new DocumentFault("", $"is not a biome field, which states a `kind` of {string.Join(", ", BiomeKinds.All)}");
        var field = Read<BiomeField>(node);
        unread = DocumentShape.Unread(node, field);
        return field;
    }

    /// <summary>Write one biome field — the form a library row stores and a map snapshots.</summary>
    public static string SerializeBiome(BiomeField field) => JsonSerializer.Serialize(field, Options);

    private static T Read<T>(JsonNode node)
    {
        try { return JsonSerializer.Deserialize<T>(node, Options)!; }
        catch (NotSupportedException ex) { throw KindFaultAt(ex); }
    }

    /// <summary>Read one material and say what of it went unread. A material is polymorphic, so the walk goes
    /// down the value rather than the declared type — a misspelled knob on a voronoi is checked against the
    /// voronoi record, which a walk over <see cref="TerrainMaterial"/> alone could not do.</summary>
    public static TerrainMaterial DeserializeMaterial(string json, out IReadOnlyList<string> unread)
    {
        var node = Upgraded(json);
        TerrainMaterial material;
        try { material = JsonSerializer.Deserialize<TerrainMaterial>(node, Options)!; }
        catch (NotSupportedException ex) { throw KindFaultAt(ex); }
        unread = DocumentShape.Unread(node, material);
        return material;
    }

    /// <summary>The kind fault at the field <paramref name="fault"/> stopped at, said the way every reader's
    /// kind fault is.</summary>
    public static DocumentFault KindFaultAt(NotSupportedException fault)
    {
        var (field, text, _) = JsonFaults.Read(fault, null);
        return new(field ?? "", text);
    }
}
