using PgmStudio.Api.Access;
using PgmStudio.Api.Services;
using PgmStudio.Data.Schema;
using PgmStudio.Contracts;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Endpoints;

/// <summary>What the library refuses: what a pattern is, what a row is called and whose it is.</summary>
internal static class LibraryRules
{
    /// <summary>A pattern saved to the library holds only one solid block or one laid log.</summary>
    /// <remarks>Set the <c>material</c> of the paint rule or band to the block itself.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Request, RuleConcern.Material, Stops = RuleStop.Read,
        Name = "pattern of one block", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string OneBlock = "LB1";

    /// <summary>A pattern saved to the library has the same material as another library entry.</summary>
    /// <remarks>Either set the <c>material</c> of the paint rule to the entry the finding names, or
    /// change the <c>params</c> of the pattern until it differs from the entry.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, RuleConcern.Material, Stops = RuleStop.Read,
        Name = "pattern held already", Group = CriteriaGroups.Request,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string PatternHeld = "LB3";

    /// <summary>A library entry's name is not made only of ASCII letters, digits, spaces, dashes and underscores,
    /// with no space at either end and none doubled.</summary>
    /// <remarks>Set the <c>name</c> of the library entry to ASCII letters, digits, spaces, dashes and underscores
    /// alone, with no space at either end and none doubled.</remarks>
    [Rule(RuleCategory.Malformed, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "name characters", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string NameCharacters = "LB4";

    /// <summary>A library entry has the same name as another entry of its kind, ignoring case.</summary>
    /// <remarks>Either change the <c>name</c> of the library entry to one that no other entry of its kind carries,
    /// or change the <c>name</c> of the entry the finding names.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "library name taken", Group = CriteriaGroups.Request,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string NameTaken = "LB5";

    /// <summary>A request may not edit or delete a built-in entry.</summary>
    /// <remarks>Either send the entry again as a new library entry with another <c>name</c>, or ask the person who
    /// runs the studio to change the built-in entry.</remarks>
    [Rule(RuleCategory.Conflict, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "built-in entry", Group = CriteriaGroups.Request,
        RefusesAt = [RuleMoments.Request], KeptInMinimal = true)]
    public const string SeededRow = "LB6";

    /// <summary>A request may not edit or delete a library entry someone else made.</summary>
    /// <remarks>Either send the entry again as a new library entry with another <c>name</c>, or ask an admin to
    /// change the entry.</remarks>
    [Rule(RuleCategory.Forbidden, RuleConcern.Request, Stops = RuleStop.Read,
        Name = "not your entry", Group = CriteriaGroups.Request, RefusesAt = [RuleMoments.Request])]
    public const string NotYours = "LB7";
}

/// <summary>What editing or deleting a library row refuses where the seed folder states it:
/// <see cref="LibraryRules.SeededRow"/>, on every kind.</summary>
public static class SeededRows
{
    /// <summary>True when the request may not edit or delete <paramref name="row"/> and the refusal has been
    /// written: <see cref="LibraryRules.SeededRow"/> at 409 for a row the seed folder states, and
    /// <see cref="LibraryRules.NotYours"/> at 403 for a row someone else made, which only its maker and an admin
    /// change; a row nothing recorded a maker for is an admin's. False otherwise, and for a row that does not
    /// exist, which the caller answers itself.</summary>
    public static async Task<bool> RefusedAsync(HttpContext http, ILibraryRow? row, string what, CancellationToken ct)
    {
        if (row is null) return false;
        if (row.SeedKey is { } seedKey)
        {
            await Refusals.WriteAsync(http, 409, "seeded row",
                [new Finding(LibraryRules.SeededRow,
                    $"the {what} '{seedKey}' is a built-in entry", Subjects: [seedKey])], ct);
            return true;
        }
        var caller = await http.RequestServices.GetRequiredService<Callers>().OfAsync(http, ct);
        if (caller.IsAdmin || row.OwnerUuid is { } owner && caller.Is(owner)) return false;
        await Refusals.WriteAsync(http, 403, "not permitted",
            [new Finding(LibraryRules.NotYours, $"the {what} is another person's library entry")], ct);
        return true;
    }
}

/// <summary>What a library row's name has to be, on every save of every kind: <see cref="LibraryRules.NameCharacters"/>
/// and <see cref="LibraryRules.NameTaken"/>.</summary>
public static partial class LibraryNaming
{
    /// <summary>True when the name is refused and the refusal has been written: 400 for its characters, 409 for a
    /// name another row of the kind in <paramref name="held"/> carries. <paramref name="self"/> is the row being
    /// edited, which may keep its own name.</summary>
    public static async Task<bool> RefusedAsync(
        HttpContext http, string? name, long? self, IEnumerable<(long Id, string Name)> held, CancellationToken ct)
    {
        if (!Valid(name))
        {
            await Refusals.WriteAsync(http, 400, "invalid name",
                [new Finding(LibraryRules.NameCharacters,
                    $"the request's `name` is '{name}', not made only of ASCII letters, digits, spaces, dashes and "
                    + "underscores, with no space at either end and none doubled", Field: "name")], ct);
            return true;
        }
        if (held.FirstOrDefault(row => row.Id != self
                && string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase)) is not { Name: { } taken } other)
            return false;
        await Refusals.WriteAsync(http, 409, "name taken",
            [new Finding(LibraryRules.NameTaken,
                $"the request's `name` is the same as the name of library entry {other.Id}, '{taken}'",
                Field: "name", Subjects: [taken])], ct);
        return true;
    }

    /// <summary>Text made into a name a library row may carry: a <c>+</c> is spelled <c>plus</c>, any other
    /// character a name may not hold becomes a space, and spaces are collapsed and trimmed — <c>Extreme hills+ M</c>
    /// is <c>Extreme hills plus M</c>, <c>Mesa (Bryce)</c> is <c>Mesa Bryce</c>.</summary>
    public static string Tidy(string text)
    {
        var spelled = new System.Text.StringBuilder(text.Length);
        foreach (var character in text)
            spelled.Append(character == '+' ? " plus "
                : char.IsAsciiLetterOrDigit(character) || character is '-' or '_' ? character.ToString() : " ");
        var tidy = string.Join(' ', spelled.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return tidy.Length == 0 ? "unnamed" : tidy;
    }

    /// <summary>Whether a name is one a library row may carry.</summary>
    public static bool Valid(string? name) => name is { Length: > 0 } && Shape().IsMatch(name);

    [System.Text.RegularExpressions.GeneratedRegex(@"^[A-Za-z0-9_-]+( [A-Za-z0-9_-]+)*$")]
    private static partial System.Text.RegularExpressions.Regex Shape();
}

/// <summary>The checks <see cref="LibraryRules"/> names that read nothing but the request.</summary>
internal static class LibraryGate
{
    /// <summary>A pattern's params, refused where they lay one block.</summary>
    public static Findings Pattern(string kind, string paramsJson)
    {
        if (IsOneBlock(kind)) return Refused(kind);
        try
        {
            return IsOneBlock(Materials.KindOf(TerrainThemeJson.DeserializeMaterial(paramsJson))) ? Refused(kind) : Findings.None;
        }
        catch { return Findings.None; }
    }

    /// <summary>Whether a material of this kind is one block instead of a pattern.</summary>
    public static bool IsOneBlock(string kind) => kind is MaterialKind.Solid or MaterialKind.LaidLog;

    private static Findings Refused(string kind) => Findings.Of(new Finding(LibraryRules.OneBlock,
        $"the pattern of kind `{kind}` holds only one block",
        Field: "params"));
}
