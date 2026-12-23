using System.Net.Http.Json;
using PgmStudio.Contracts;

namespace PgmStudio.Client.Components;

/// <summary>Every rule of the studio, asked once per page load and shared.</summary>
public sealed class RuleBook(HttpClient http)
{
    private Task<IReadOnlyList<RuleDto>>? rules;

    /// <summary>The rules in the order the server lists them; empty where the server did not answer.</summary>
    public Task<IReadOnlyList<RuleDto>> RulesAsync() => rules ??= LoadRulesAsync();

    /// <summary>The rule called <paramref name="asked"/>, else the first with it as its id, or null.</summary>
    public static RuleDto? Find(IReadOnlyList<RuleDto> rules, string? asked) => asked is null ? null
        : rules.FirstOrDefault(rule => rule.Name == asked) ?? rules.FirstOrDefault(rule => rule.Rule == asked);

    /// <summary>Set the level of the id <paramref name="rule"/>, or take it off with a null <paramref name="level"/>; false where refused.</summary>
    public async Task<bool> SetLevelAsync(string rule, string? level)
    {
        using var answer = level is null
            ? await http.DeleteAsync($"api/rules/{Uri.EscapeDataString(rule)}/level")
            : await http.PutAsJsonAsync($"api/rules/{Uri.EscapeDataString(rule)}/level", new RuleLevelRequest(level));
        if (!answer.IsSuccessStatusCode) return false;
        var updated = (await answer.Content.ReadFromJsonAsync<List<RuleDto>>() ?? []).ToDictionary(row => row.Name);
        if (rules is { IsCompletedSuccessfully: true } loaded)
            rules = Task.FromResult<IReadOnlyList<RuleDto>>([.. loaded.Result.Select(row => updated.GetValueOrDefault(row.Name, row))]);
        return true;
    }

    private async Task<IReadOnlyList<RuleDto>> LoadRulesAsync()
    {
        try { return await http.GetFromJsonAsync<List<RuleDto>>("api/rules") ?? []; }
        catch (HttpRequestException)
        {
            rules = null;
            return [];
        }
    }
}
