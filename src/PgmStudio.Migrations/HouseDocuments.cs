using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PgmStudio.Migrations;

/// <summary>Splits the house styles in a stored document into forms and paints.</summary>
/// <param name="library">The houses a document may name.</param>
internal sealed class HouseDocuments(IReadOnlyList<OldHouseLibrary.House> library)
{
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static readonly string[] RoomKinds = ["wool", "spawn"], RoomLists = ["spawns", "wools"], Naming = ["library", "row", "hash", "kind"];

    /// <summary>What a document says once its houses are split; null means leave it.</summary>
    /// <param name="document">A layout, a refinement or an intent.</param>
    internal byte[]? Converted(byte[] document)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(Encoding.UTF8.GetString(document)); }
        catch (JsonException) { return null; }
        return root is JsonObject stated && Split(stated) ? Encoding.UTF8.GetBytes(stated.ToJsonString(Plain)) : null;
    }

    /// <summary>Splits every house of a document in place, and says whether it held one.</summary>
    internal bool Split(JsonObject document)
    {
        var changed = document["dressing"] is JsonObject dressing && Dressing(dressing);
        if (document["roomStyles"] is JsonObject rooms)
            foreach (var kind in RoomKinds)
                if (rooms[kind] is JsonObject style && !style.ContainsKey("style"))
                {
                    var (form, paint) = Of(style);
                    rooms[kind] = new JsonObject { ["style"] = form, ["paint"] = paint };
                    changed = true;
                }
        foreach (var list in RoomLists)
            foreach (var house in (document[list] as JsonArray ?? []).OfType<JsonObject>().Select(room => room["house"]).OfType<JsonObject>())
            {
                changed |= Unslabbed(house);
                if (house["style"] is JsonObject style && !house.ContainsKey("paint"))
                {
                    (house["style"], house["paint"]) = Of(style);
                    changed = true;
                }
            }
        return changed;
    }

    private bool Dressing(JsonObject dressing)
    {
        if (dressing.ContainsKey("paints")) return false;
        var houses = (dressing["props"] as JsonArray ?? []).OfType<JsonObject>().Where(prop => Word(prop["kind"]) == "house").ToList();
        foreach (var house in houses) Unslabbed(house);
        var styles = dressing["styles"] as JsonObject ?? [];
        var paints = new JsonObject();
        foreach (var (key, recipe) in styles.ToList())
            if (recipe is JsonObject held && Word(held["kind"]) == "house") (styles[key], paints[key]) = Recipe(held);
        foreach (var house in houses.Where(house => Word(house["style"]) is null))
        {
            var (recipe, paint) = Recipe(house["style"] as JsonObject ?? []);
            var key = styles.FirstOrDefault(entry => JsonNode.DeepEquals(entry.Value, recipe) && JsonNode.DeepEquals(paints[entry.Key], paint)).Key ?? Free("building", styles);
            (styles[key], paints[key], house["style"]) = (recipe, paint, key);
        }
        foreach (var house in houses)
            if (Word(house["style"]) is { Length: > 0 } key) house["paint"] = key;
        if (houses.Count == 0 && paints.Count == 0) return false;
        if (styles.Count > 0 && styles.Parent is null) dressing["styles"] = styles;
        dressing["paints"] = paints;
        return true;
    }

    private static bool Unslabbed(JsonObject house) =>
        (house["wings"] as JsonArray ?? []).OfType<JsonObject>().Select(wing => wing["spec"]).OfType<JsonObject>().Count(spec => spec.Remove("roofSlab")) > 0;

    private (JsonObject Recipe, JsonNode Paint) Recipe(JsonObject stated)
    {
        var (form, paint) = Of(stated["library"] is not null || !stated.ContainsKey("shell") ? stated : stated["shell"] as JsonObject ?? []);
        return (form.ContainsKey("library") ? With(form, "kind", "house") : new JsonObject { ["kind"] = "house", ["shell"] = form }, paint);
    }

    private (JsonObject Form, JsonNode Paint) Of(JsonObject stated)
    {
        if (stated["library"] is not { } name) return HouseSplit.Of(stated);
        var beside = new JsonObject(stated.Where(member => !Naming.Contains(member.Key)).Select(member => KeyValuePair.Create(member.Key, member.Value?.DeepClone())));
        var named = library.FirstOrDefault(house => Word(name) is { } called ? string.Equals(house.Name, called, StringComparison.OrdinalIgnoreCase) : name.ToJsonString() == house.Id.ToString());
        if (beside.Count == 0 || named is null) return (new JsonObject { ["library"] = name.DeepClone() }, new JsonObject { ["library"] = name.DeepClone() });
        return HouseSplit.Of(LaidOver(named.Style, beside["shell"] as JsonObject ?? beside));
    }

    private static JsonObject LaidOver(JsonObject under, JsonObject over)
    {
        var laid = (JsonObject)under.DeepClone();
        foreach (var (key, value) in over)
            laid[key] = value is JsonObject part && laid[key] is JsonObject held && !part.ContainsKey("library") && !part.ContainsKey("use") ? LaidOver(held, part) : value?.DeepClone();
        return laid;
    }

    private static JsonObject With(JsonObject held, string name, string word)
    {
        held[name] = word;
        return held;
    }

    private static string Free(string name, JsonObject taken)
    {
        var free = name;
        for (var number = 2; taken.ContainsKey(free); number++) free = $"{name}-{number}";
        return free;
    }

    private static string? Word(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var word) ? word : null;
}
