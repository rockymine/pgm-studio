using System.Net.Http.Json;
using PgmStudio.Contracts;

namespace PgmStudio.Client.Components;

/// <summary>The blocks of the game by name, as the studio lists them, loaded once before the first page.</summary>
public static class BlockNames
{
    private static Dictionary<string, BlockDto> byName = [];

    /// <summary>Loads the list; a failed load leaves every name unknown.</summary>
    public static async Task LoadAsync(HttpClient http)
    {
        try
        {
            var blocks = await http.GetFromJsonAsync<List<BlockDto>>("api/blocks") ?? [];
            byName = blocks.ToDictionary(block => block.Name, StringComparer.Ordinal);
        }
        catch (Exception fault) when (fault is HttpRequestException or System.Text.Json.JsonException) { byName = []; }
    }

    /// <summary>The block of a name, or null for one the studio has not listed.</summary>
    public static BlockDto? Of(string name) => byName.GetValueOrDefault(name);

    /// <summary>The id of a named block, or 0 for one the studio has not listed.</summary>
    public static int IdOf(string name) => Of(name)?.Id ?? 0;

    /// <summary>Whether the id belongs to a grouping of blocks.</summary>
    public static bool Is(int id, string tag) => byName.Values.Any(block => block.Id == id && block.Tags.Contains(tag));
}
