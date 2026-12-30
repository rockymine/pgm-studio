namespace PgmStudio.Vocabulary;

/// <summary>The two pieces of a finding's message every check writes the same way: a count with its noun, and a
/// list of ids.</summary>
public static class Wording
{
    /// <summary>A count and its noun: "1 block", "3 blocks"; <paramref name="plural"/> where the noun does not
    /// take an s.</summary>
    public static string Count(int count, string singular, string? plural = null) =>
        count == 1 ? $"1 {singular}" : $"{count} {plural ?? singular + "s"}";

    /// <summary>The words with their first letter as a capital and the rest untouched; empty stays empty.</summary>
    public static string Capitalised(string words) => words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];

    /// <summary>Ids as a message names them: "'a'", "'a' and 'b'", "'a', 'b' and 'c'".</summary>
    public static string Ids(IEnumerable<string> ids)
    {
        var quoted = ids.Select(id => $"'{id}'").ToList();
        return quoted.Count <= 1 ? string.Concat(quoted) : $"{string.Join(", ", quoted[..^1])} and {quoted[^1]}";
    }

    /// <summary>Whether two names differ by at most two letters put in, left out or changed.</summary>
    public static bool Near(string one, string other)
    {
        if (Math.Abs(one.Length - other.Length) > 2) return false;
        var above = Enumerable.Range(0, other.Length + 1).ToArray();
        for (var i = 1; i <= one.Length; i++)
        {
            var row = new int[other.Length + 1];
            row[0] = i;
            for (var j = 1; j <= other.Length; j++)
                row[j] = Math.Min(Math.Min(row[j - 1], above[j]) + 1, above[j - 1] + (one[i - 1] == other[j - 1] ? 0 : 1));
            above = row;
        }
        return above[other.Length] <= 2;
    }

    /// <summary>The edge of a band of blocks a measured number broke: "less than 10 blocks", "more than 20
    /// blocks".</summary>
    public static string Beyond(int value, int low, int high) =>
        value < low ? $"less than {low} blocks" : $"more than {high} blocks";
}
