using System.Net;
using System.Text.RegularExpressions;
using PgmStudio.Contracts;
using PgmStudio.Vocabulary;

namespace PgmStudio.Client.Components;

/// <summary>The words the client puts on a rule: labels for its category, group, subject and verdict, and its text on one line.</summary>
public static partial class RuleWords
{
    /// <summary>A category as the action it asks for, with the line that says when it applies.</summary>
    public sealed record Action(RuleCategory Category, string Label, string Says, bool AuthorFixes);

    /// <summary>The nine categories in the order an author meets them; the last three are not the author's to
    /// fix, and a list draws a divider before them.</summary>
    public static readonly IReadOnlyList<Action> Actions =
    [
        new(RuleCategory.Malformed, "Fix the format", "The file or field can't be read as written.", true),
        new(RuleCategory.Unknown, "Fix a name", "It names something that doesn't exist.", true),
        new(RuleCategory.Conflict, "Choose which wins", "Two things you asked for disagree.", true),
        new(RuleCategory.Unsatisfiable, "Change the design", "What you asked for can't all be true at once.", true),
        new(RuleCategory.Unplayable, "Make it playable", "The map builds, but players can't play it as it is.", true),
        new(RuleCategory.Unfinished, "Set the defaults", "The map plays, but part of it was left at a default nobody chose.", true),
        new(RuleCategory.Forbidden, "Ask for something else", "The studio doesn't allow this.", false),
        new(RuleCategory.Unavailable, "Try again later", "Something the studio depends on didn't answer.", false),
        new(RuleCategory.Internal, "Report it", "This is a fault in the studio, not in your map.", false),
    ];

    public static Action ActionOf(RuleCategory category) => Actions.First(action => action.Category == category);

    /// <summary>A group as a list heads it.</summary>
    public static string GroupLabel(string group) => Capital(group);

    /// <summary>What a rule says on one line: what a criterion asks, else what the rule finds wrong.</summary>
    public static string Summary(RuleDto rule) =>
        FirstSentence((rule.Criterion is null ? rule.Means : rule.Asks) ?? rule.Asks ?? "");

    /// <summary>A subject as an author says it.</summary>
    public static string ConcernLabel(RuleConcern concern) => concern switch
    {
        RuleConcern.Intent => "game settings",
        RuleConcern.Feature => "decoration",
        RuleConcern.Terrain => "ground",
        RuleConcern.Style => "pattern",
        RuleConcern.Theme => "palette",
        _ => concern.ToString().ToLowerInvariant(),
    };

    /// <summary>Whether a rule is declared in <c>LayoutRules</c>.</summary>
    public static bool IsLayoutRule(RuleDto rule) => rule.Owner?.StartsWith(LayoutOwner, StringComparison.Ordinal) == true;

    private const string LayoutOwner = "PgmStudio.Vocabulary.LayoutRules.";

    /// <summary>What a layout rule is, beside its name.</summary>
    public const string LayoutSays = "How a good map is laid out. The studio measures plans against it.";

    /// <summary>The word a list shows beside a rule: its action, else its verdict, else that it is a method.</summary>
    public static string KindWord(RuleDto rule) =>
        IsLayoutRule(rule) ? "Layout rule" : rule.Category is { } category ? ActionOf(category).Label
        : rule.Verdict is { } verdict ? Capital(verdict) : "Method";

    /// <summary>What a finding of a rule does where no setting states a level.</summary>
    public static string VerdictSays(RuleDto rule) => rule.Verdict switch
    {
        Verdicts.Refusal => $"Stops the work where it is a problem{MomentsSay(rule)}, and shows beside the result where it is a warning.",
        Verdicts.Decline => "Leaves the piece out, and the rest is built.",
        Verdicts.Complaint => "Never stops the work: the finding is a warning beside the result.",
        Verdicts.Report => "Never stops the work: the finding is a report beside the result.",
        _ => "States how something is worked out. No check stops a map on it.",
    };

    private static string MomentsSay(RuleDto rule) =>
        rule.RefusesAt is { Count: > 0 } moments ? $", {string.Join(" and ", moments.Select(MomentLabel))}" : "";

    private static string MomentLabel(string moment) => moment switch
    {
        RuleMoments.Request => "when a request is read",
        RuleMoments.List => "before the first block is placed",
        RuleMoments.Stage => "after each stage of the build",
        RuleMoments.Map => "on the finished map",
        _ => "when the map.xml is written",
    };

    private static string Capital(string word) => char.ToUpperInvariant(word[0]) + word[1..];

    /// <summary>A rule's text without its markdown, as plain words.</summary>
    public static string Plain(string text) =>
        Emphasis().Replace(text.Replace("**", "").Replace("`", ""), "$1$2");

    /// <summary>The first sentence of a rule's text, for a row that is one line.</summary>
    public static string FirstSentence(string text)
    {
        var plain = Plain(text);
        return Sentence().Match(plain) is { Success: true } first ? first.Groups[1].Value : plain;
    }

    /// <summary>A rule's text as HTML: bold, italics and code marked, everything else escaped.</summary>
    public static string Inline(string text)
    {
        var html = WebUtility.HtmlEncode(text);
        html = Bold().Replace(html, "<b>$1</b>");
        html = Emphasis().Replace(html, "$1<i>$2</i>");
        return Code().Replace(html, "<code>$1</code>");
    }

    [GeneratedRegex(@"^(.{12,}?[.!?])(\s|$)", RegexOptions.Singleline)] private static partial Regex Sentence();
    [GeneratedRegex(@"\*\*([^*]+)\*\*")] private static partial Regex Bold();
    [GeneratedRegex(@"(^|[\s(])\*([^*\s][^*]*?)\*(?=[\s.,;:)]|$)")] private static partial Regex Emphasis();
    [GeneratedRegex(@"`([^`]+)`")] private static partial Regex Code();
}
