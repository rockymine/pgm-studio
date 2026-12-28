using System.Text.Json;

namespace PgmStudio.Vocabulary;

/// <summary>Finds the places where a list of a JSON document holds <c>null</c>.</summary>
public static class EmptyEntries
{
    /// <summary>Those places as paths in the document's own words; none where the text does not read as JSON.</summary>
    public static IReadOnlyList<string> In(ReadOnlySpan<byte> json)
    {
        var found = new List<string>();
        var open = new Stack<(string Path, int? Next)>();
        var reader = new Utf8JsonReader(json, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var name = "";
        try
        {
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.PropertyName) { name = reader.GetString()!; continue; }
                if (reader.TokenType is JsonTokenType.EndObject or JsonTokenType.EndArray) { open.Pop(); continue; }
                var place = "";
                if (open.TryPop(out var holder))
                {
                    var inList = holder.Next is not null;
                    place = holder.Next is { } at ? $"{holder.Path}[{at}]" : holder.Path.Length == 0 ? name : $"{holder.Path}.{name}";
                    open.Push(inList ? (holder.Path, holder.Next + 1) : holder);
                    if (inList && reader.TokenType == JsonTokenType.Null) found.Add(place);
                }
                if (reader.TokenType == JsonTokenType.StartObject) open.Push((place, null));
                if (reader.TokenType == JsonTokenType.StartArray) open.Push((place, 0));
            }
        }
        catch (JsonException) { return []; }
        return found;
    }
}
