using System.Text.Json;
using System.Text.Json.Serialization;
using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>A kit as the library keeps it: read with no unknown field, written without the fields it leaves unsaid.</summary>
public static class KitText
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>What keeps <paramref name="json"/> from being a kit PGM reads; empty for a good one.</summary>
    public static Findings Check(string json)
    {
        if (DocumentBinding.Unbindable("kitJson", json, body => Read(body)) is { } unreadable) return Findings.Of(unreadable);
        return Read(json) is { } kit
            ? FieldCheck.Of(KitFields.Rows, new MapIntent { Kits = [kit] })
            : Findings.Of(new Finding(RequestRules.Unreadable, "`kitJson` states no kit", Field: "kitJson"));
    }

    public static KitIntent? Read(string json) => JsonSerializer.Deserialize<KitIntent>(json, Options);

    /// <summary>A stored row's kit, a field it no longer knows passed over.</summary>
    public static KitIntent? Stored(string json) => JsonSerializer.Deserialize<KitIntent>(json, JsonSerializerOptions.Web);

    public static string Write(KitIntent kit) => JsonSerializer.Serialize(kit, Options);
}
