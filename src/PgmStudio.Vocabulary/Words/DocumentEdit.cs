using System.Text.Json;
using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>The names of the four documents a studio-authored map is stated in: the refinement stating what its
/// source's layout and intent cannot, the places saying what the board is for, the layout that is built, and the
/// intent it is played for. Spelled by the studio that keeps them, the edits that name one, and every reader of a
/// map's changes. The documents themselves, loaded, are <c>MapDocuments</c>.</summary>
public static class DocumentNames
{
    public const string Refinement = "refinement", Places = "places", Layout = "layout", Intent = "intent";

    /// <summary>The four, in the order a map is stated in them.</summary>
    public static readonly string[] All = [Refinement, Places, Layout, Intent];

    /// <summary>What an edit names when its change lands on the request a refusal answered rather than on a
    /// document: a route or query parameter the request is sent again with. Not one of <see cref="All"/>,
    /// since the studio keeps no request.</summary>
    public const string Request = "request";
}

/// <summary>One change to a document at one path, as a finding proposes it or as it landed.</summary>
/// <param name="Document">`refinement`, `places`, `layout`, `intent`, or `request` for a parameter.</param>
/// <param name="Path">Dots between members, ids or indexes in brackets: `modifiers[hill].mask`.</param>
/// <param name="Op">`add` appends, `set` replaces, `move` sets x and z, `remove` deletes.</param>
/// <param name="Value">What is added, set or moved to; null on a remove.</param>
/// <param name="Says">The change in one sentence.</param>
/// <param name="Before">What the path held; absent on a proposed change.</param>
public sealed record DocumentEdit(
    string Document, string Path, string Op, JsonElement Value, string Says,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? Before = null)
{
    public const string Add = "add", Set = "set", Move = "move", Remove = "remove";

    /// <summary>An edit whose value is built from an anonymous object or a dictionary, serialized the way
    /// the document states it.</summary>
    public static DocumentEdit Of(string document, string path, string op, object value, string says) =>
        new(document, path, op, JsonSerializer.SerializeToElement(value), says);
}
