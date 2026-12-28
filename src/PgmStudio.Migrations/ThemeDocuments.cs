using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PgmStudio.Migrations;

/// <summary>Turns the themes of a stored document into paint rules.</summary>
/// <param name="library">The themes of four parts a document may name.</param>
internal sealed class ThemeDocuments(IReadOnlyList<ThemeDocuments.Old> library)
{
    /// <summary>One theme of the library.</summary>
    /// <param name="Id">Its row.</param>
    /// <param name="Name">Its name.</param>
    /// <param name="Theme">Its four parts.</param>
    internal sealed record Old(long Id, string Name, JsonObject Theme);

    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string[] Naming = ["library", "row", "hash"];

    /// <summary>What a document says once its themes are paint rules; null means leave it.</summary>
    /// <param name="document">A layout or a refinement.</param>
    internal byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        return root is JsonObject stated && Convert(stated) ? Encoding.UTF8.GetBytes(stated.ToJsonString(Plain)) : null;
    }

    /// <summary>Rewrites the themes of a document, and answers whether any changed.</summary>
    internal bool Convert(JsonObject document)
    {
        if (document["themes"] is not JsonObject themes) return false;
        var map = document["mapTheme"] is JsonValue named && named.TryGetValue<string>(out var id) ? id
            : document.ContainsKey("layers") ? null : themes.FirstOrDefault().Key;
        var old = themes.Where(theme => theme.Value is JsonObject stated && !stated.ContainsKey("paint"))
            .Select(theme => (theme.Key, Theme: Whole((JsonObject)theme.Value!))).ToList();
        var ground = old.Find(theme => theme.Key == map).Theme ?? (themes[map ?? ""] is JsonObject said ? Named(said)?.Theme : null) ?? [];
        foreach (var (key, theme) in old)
            if (theme is not null) themes[key] = ThemeRules.Of(theme, key != map && theme["edgesFromGround"] is JsonValue over && over.TryGetValue<bool>(out var lies) && lies ? ground : null);
        return old.Any(theme => theme.Theme is not null);
    }

    private Old? Named(JsonObject stated)
    {
        if (stated["library"] is not { } name) return null;
        var called = name is JsonValue value && value.TryGetValue<string>(out var word) ? word : null;
        return library.FirstOrDefault(old => called is null ? name.ToJsonString() == old.Id.ToString() : string.Equals(old.Name, called, StringComparison.OrdinalIgnoreCase));
    }

    private JsonObject? Whole(JsonObject stated)
    {
        if (stated["library"] is null) return stated;
        var beside = stated.Where(member => !Naming.Contains(member.Key)).ToList();
        if (beside.Count == 0 || Named(stated) is not { } found) return null;
        var laid = (JsonObject)found.Theme.DeepClone();
        foreach (var (key, part) in beside)
            if (part is JsonObject over && laid[key] is JsonObject under && !over.ContainsKey("kind") && !over.ContainsKey("library") && !over.ContainsKey("use"))
                foreach (var (field, member) in over) under[field] = member?.DeepClone();
            else laid[key] = part?.DeepClone();
        return laid;
    }
}
