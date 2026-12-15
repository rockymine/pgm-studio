using System.Text.RegularExpressions;

namespace PgmStudio.Vocabulary;

/// <summary>One writing rule: a stable id and the sentence a report prints beside every text that breaks it.</summary>
/// <param name="Id">The rule's word, as a report and a suppression name it.</param>
/// <param name="Says">What the rule asks for, in one sentence.</param>
public sealed record WritingRule(string Id, string Says);

/// <summary>One place a text breaks a <see cref="WritingRule"/>, with the words that break it.</summary>
public sealed record WritingFault(WritingRule Rule, string Excerpt)
{
    public override string ToString() => $"{Rule.Id}: {Excerpt}";
}

/// <summary>The marks a surface may forbid. Each is checked outside code spans, except <see cref="Backticks"/>.</summary>
[Flags]
public enum Marks
{
    None = 0,
    Dashes = 1,
    Arrows = 2,
    Comparisons = 4,
    Semicolons = 8,
    Parentheses = 16,
    Backticks = 32,
    CurlyQuotes = 64,
    Equals = 128,
}

/// <summary>The phrase checks a surface opts into.</summary>
[Flags]
public enum PhraseChecks
{
    None = 0,
    Hedges = 1,
    Contrast = 2,
    History = 4,
    RetiredWords = 8,
    CodeNames = 16,
    MapNames = 32,
    Reasons = 64,
    Likeness = 128,
    TaskIds = 256,
}

/// <summary>
/// One kind of text and the limits it is held to: how many words, how many sentences, which marks and which
/// phrases. Every check over studio text reads its limits from here.
/// </summary>
/// <param name="Name">The surface's name, as a report prints it.</param>
/// <param name="Words">The most words one text may hold.</param>
/// <param name="Sentences">The most sentences one text may hold.</param>
/// <param name="Forbidden">The marks the text may not use.</param>
/// <param name="Checks">The phrase checks the text is held to.</param>
public sealed record TextSurface(string Name, int Words, int Sentences, Marks Forbidden, PhraseChecks Checks);

/// <summary>Every surface the studio writes text on, with its limits.</summary>
public static class TextSurfaces
{
    private const int Unlimited = int.MaxValue;

    private const Marks Plain = Marks.Dashes | Marks.Arrows | Marks.Comparisons | Marks.Semicolons | Marks.Equals;

    private const Marks Screen = Plain | Marks.CurlyQuotes;

    /// <summary>A rule's <c>means</c> or <c>fix</c>, as <c>GET /api/rules</c> serves it.</summary>
    public static readonly TextSurface RuleText = new("rule text", 35, Unlimited, Plain | Marks.Parentheses,
        PhraseChecks.Hedges | PhraseChecks.RetiredWords | PhraseChecks.CodeNames);

    /// <summary>A glossary definition, read in a tooltip and by an agent before a run.</summary>
    public static readonly TextSurface GlossaryDefinition = new("glossary definition", 30, Unlimited,
        Marks.Backticks | Marks.Dashes | Marks.Arrows | Marks.Comparisons, PhraseChecks.RetiredWords);

    /// <summary>A route's OpenAPI summary: the one line the route list shows.</summary>
    public static readonly TextSurface RouteSummary = new("route summary", 15, 1, Plain | Marks.Parentheses,
        PhraseChecks.Contrast | PhraseChecks.History | PhraseChecks.CodeNames | PhraseChecks.MapNames);

    /// <summary>A prose paragraph in a document an agent or a person reads: a brief, a skill, a doc.</summary>
    public static readonly TextSurface DocParagraph = new("doc paragraph", 110, 4, Marks.Dashes | Marks.Arrows,
        PhraseChecks.Contrast | PhraseChecks.History | PhraseChecks.MapNames);

    /// <summary>A list item, a table cell or a heading in a document: the paragraph's marks and phrases, with no
    /// budget of its own.</summary>
    public static readonly TextSurface DocFragment = DocParagraph with { Name = "doc fragment", Words = Unlimited, Sentences = Unlimited };

    /// <summary>One entry on the task board, from its bullet to the next bullet or heading. A task may name the
    /// map it came from, so another agent can look at the cause.</summary>
    public static readonly TextSurface BoardEntry = new("board entry", 250, Unlimited, Marks.Dashes | Marks.Arrows,
        PhraseChecks.Contrast | PhraseChecks.History);

    /// <summary>A field label on a screen.</summary>
    public static readonly TextSurface UiLabel = new("label", 4, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>A section title on a screen.</summary>
    public static readonly TextSurface UiSectionTitle = new("section title", 3, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>The unset value a field shows.</summary>
    public static readonly TextSurface UiPlaceholder = new("placeholder", 3, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>A tooltip naming an action.</summary>
    public static readonly TextSurface UiTooltip = new("tooltip", 6, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>One option of a choice.</summary>
    public static readonly TextSurface UiOption = new("option", 3, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>A button.</summary>
    public static readonly TextSurface UiButton = new("button", 4, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>The help behind a field's "?".</summary>
    public static readonly TextSurface UiHelp = new("help", 40, 3, Screen, PhraseChecks.RetiredWords);

    /// <summary>A note under a field.</summary>
    public static readonly TextSurface UiNote = new("note", 20, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>A computed readout.</summary>
    public static readonly TextSurface UiReadout = new("readout", 25, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>A description under a heading.</summary>
    public static readonly TextSurface UiDescription = new("description", 25, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>What an empty list says.</summary>
    public static readonly TextSurface UiEmptyState = new("empty state", 20, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>The sentence beside one option.</summary>
    public static readonly TextSurface UiOptionNote = new("option note", 12, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>What a failed action says.</summary>
    public static readonly TextSurface UiFailure = new("failure", 20, Unlimited, Screen, PhraseChecks.RetiredWords);

    /// <summary>Why a control is closed to the caller.</summary>
    public static readonly TextSurface UiReason = new("reason", 20, Unlimited, Screen, PhraseChecks.RetiredWords);

    private const PhraseChecks Comment = PhraseChecks.Contrast | PhraseChecks.History | PhraseChecks.Reasons
        | PhraseChecks.Likeness | PhraseChecks.TaskIds;

    /// <summary>The summary of a type's docstring.</summary>
    public static readonly TextSurface CodeTypeSummary = new("type summary", 25, 1, Marks.Dashes | Marks.Arrows, Comment);

    /// <summary>The summary of a member's docstring.</summary>
    public static readonly TextSurface CodeMemberSummary = new("member summary", 20, 1, Marks.Dashes | Marks.Arrows, Comment);

    /// <summary>One <c>param</c>, <c>typeparam</c> or <c>returns</c> of a docstring.</summary>
    public static readonly TextSurface CodeParam = new("param", 12, 1, Marks.Dashes | Marks.Arrows, Comment);

    /// <summary>A block of <c>//</c> lines, or one beside a statement.</summary>
    public static readonly TextSurface CodeLineComment = new("line comment", 25, 2, Marks.Dashes | Marks.Arrows, Comment);

    /// <summary>A single word on a screen with no budget of its own: a unit, a glossary term.</summary>
    public static readonly TextSurface UiWord = new("word", Unlimited, Unlimited, Screen, PhraseChecks.None);

    /// <summary>Every surface, for a report that lists them.</summary>
    public static IReadOnlyList<TextSurface> All { get; } =
    [
        RuleText, GlossaryDefinition, RouteSummary, DocParagraph, DocFragment, BoardEntry, UiLabel, UiSectionTitle, UiPlaceholder, UiTooltip,
        UiOption, UiButton, UiHelp, UiNote, UiReadout, UiDescription, UiEmptyState, UiOptionNote, UiFailure, UiReason, UiWord,
        CodeTypeSummary, CodeMemberSummary, CodeParam, CodeLineComment,
    ];
}

/// <summary>
/// <b>The studio's writing rules, and the one check every text is held to.</b> A surface states its limits in
/// <see cref="TextSurfaces"/>; <see cref="Check"/> reads a text against them and answers every fault.
/// </summary>
public static class Writing
{
    public static readonly WritingRule Length = new("length", "A text stays within its surface's word budget.");
    public static readonly WritingRule SentenceCount = new("sentences", "A text stays within its surface's sentence budget.");
    public static readonly WritingRule Mark = new("mark", "A text uses plain words in place of dashes, arrows and other marks its surface forbids.");
    public static readonly WritingRule Hedge = new("hedge", "A text states the number where it would say usually, typically or enough.");
    public static readonly WritingRule Contrast = new("contrast", "A text says what a thing is and does, and leaves out what it is not.");
    public static readonly WritingRule History = new("history", "A text describes what is there now, and git keeps what changed.");
    public static readonly WritingRule RetiredWord = new("retired-word", "A text uses the glossary's term for a word the glossary has retired.");
    public static readonly WritingRule CodeName = new("code-name", "A text names no code, rule id, endpoint or file.");
    public static readonly WritingRule MapName = new("map-name", "A text in the studio names no existing map or built board.");
    public static readonly WritingRule Reason = new("reason", "A comment states what the code does and leaves the reason to the code itself.");
    public static readonly WritingRule Likeness = new("likeness", "A comment describes its own code and compares it with no other type.");
    public static readonly WritingRule TaskId = new("task-id", "A comment cites no task from the board; a rule id is allowed.");
    public static readonly WritingRule Foreign = new("foreign", "A line comment names the outside rule the code follows, such as PGM, Minecraft or a library.");
    public static readonly WritingRule PrivateDoc = new("private-doc", "A docstring states a public contract; a private member says it with its name and type.");
    public static readonly WritingRule Paragraphs = new("paragraphs", "A docstring is one summary, with no para and no remarks.");
    public static readonly WritingRule LongerThanCode = new("longer-than-code", "A member's docstring has no more lines than the code it describes.");
    public static readonly WritingRule Repeated = new("repeated", "A comment repeats no ten words that a comment in another file holds.");

    /// <summary>Every rule, for a report that lists them.</summary>
    public static IReadOnlyList<WritingRule> Rules { get; } =
        [Length, SentenceCount, Mark, Hedge, Contrast, History, RetiredWord, CodeName, MapName,
         Reason, Likeness, TaskId, Foreign, PrivateDoc, Paragraphs, LongerThanCode, Repeated];

    /// <summary>The rules a code comment is held to by its shape, which a checker reading the source applies.</summary>
    public static IReadOnlyList<WritingRule> CommentShapeRules { get; } = [Foreign, PrivateDoc, Paragraphs, LongerThanCode, Repeated];

    /// <summary>Phrasings that give a reason or tell a what-if.</summary>
    public static IReadOnlyList<Regex> ReasonPhrases { get; } =
    [
        new(@"\b(?:because|so that|which is why|that is why|in order to|otherwise|lest|would|could|wouldn't|couldn't)\b", RegexOptions.IgnoreCase),
        new(@"\b(?:the|for the|that is the|which is the) reason\b", RegexOptions.IgnoreCase),
        new(@"\bwithout (?:it|this|that|them)\b", RegexOptions.IgnoreCase),
        new(@"(?:^|[,;] )since\b", RegexOptions.IgnoreCase),
    ];

    /// <summary>Phrasings that describe a type by another one.</summary>
    public static IReadOnlyList<Regex> LikenessPhrases { get; } =
    [
        new(@"\b(?:unlike|mirrors|counterpart|sibling|just as|similar to|identical to|the twin of)\b", RegexOptions.IgnoreCase),
        new(@"\bthe same (?:[\w'-]+ ){0,2}as\b", RegexOptions.IgnoreCase),
        new(@"\b[Ll]ike (?:the |a |an )?[A-Z][a-z]+[A-Z]\w*"),
    ];

    /// <summary>A task id on the board, leaving out the rules <c>G1</c> to <c>G8</c> and migration numbers.</summary>
    public static Regex TaskIdShape { get; } =
        new(@"\b(?:(?:TS|TC|TE|TG|TH|TL|WE|WS|PG|GP|RP|CV|TN|SP|B|N|S|P|A|C)\d+|G(?:9|[1-9]\d+)|M\d{1,3})\b");

    /// <summary>The outside sources a line comment may name: the server, the game, a library or the toolchain.</summary>
    public static Regex ForeignSource { get; } = new(
        @"\b(?:PGM|Minecraft|Mojang|Anvil|NBT|fNbt|Bukkit|Blazor|WASM|WebAssembly|ASP\.NET|Kestrel|linq2db|MariaDB|MySQL|MySqlConnector|FluentMigrator|FastEndpoints|NSwag|OpenAPI|TUnit|Roslyn|Parquet|NetTopologySuite|NTS|JavaScript|browser|DOM|WebGL|Canvas|SVG|CSS|Node|compiler|SDK|ReSharper|CS\d{4}|CA\d{4}|IDE\d{4})\b|\.NET\b");

    private static readonly (Marks Mark, string Characters)[] MarkCharacters =
    [
        (Marks.Dashes, "—–"), (Marks.Arrows, "→←↔⇒"), (Marks.Comparisons, "≥≤"), (Marks.Semicolons, ";"),
        (Marks.Parentheses, "()"), (Marks.Backticks, "`"), (Marks.CurlyQuotes, "’‘“”"), (Marks.Equals, "="),
    ];

    /// <summary>Words that stand where a number belongs.</summary>
    public static IReadOnlyList<string> Hedges { get; } = ["usual", "usually", "typical", "typically", "too", "enough"];

    /// <summary>Phrasings that describe a thing by what it is not, or by what it is set against.</summary>
    public static IReadOnlyList<Regex> ContrastPhrases { get; } =
    [
        new(@"\brather than\b", RegexOptions.IgnoreCase),
        new(@"\b(?:is|are|was|were)(?: not|n't) (?:an?|the|one)\b", RegexOptions.IgnoreCase),
        new(@"\b(?:is|are|was|were|does|do)(?: not|n't) (?:[\w'-]+ ){0,4}?[\w'-]+,? (?:but|because|since)\b", RegexOptions.IgnoreCase),
        new(@"\bnot (?:an?|the) [\w'-]+(?: [\w'-]+){0,2},? but\b", RegexOptions.IgnoreCase),
        new(@"\w, not (?:an?|the) \w+", RegexOptions.IgnoreCase),
    ];

    /// <summary>Phrasings that recount what a thing used to be.</summary>
    public static IReadOnlyList<Regex> HistoryPhrases { get; } =
    [
        new(@"\b(?:used to|until now|no longer|anymore|any more|previously|was once|the old (?:way|code|path))\b",
            RegexOptions.IgnoreCase),
    ];

    /// <summary>The shapes a built board's slug takes: a model-named board and a numbered round board.</summary>
    public static IReadOnlyList<Regex> BoardSlugs { get; } =
    [
        new(@"\b(?:opus|sonnet|fable|haiku)\d*[a-z]?-[a-z][a-z0-9-]+\b"),
        new(@"\bmap-[a-z]+-r\d+\b"),
    ];

    private static readonly Regex CodeSpan = new("`[^`]*`");

    private static readonly Regex SentenceEnd = new(@"(?<=[.!?])\s+");

    /// <summary>The text with every code span taken out, which is what the prose rules read.</summary>
    public static string Prose(string text) => CodeSpan.Replace(text, " ");

    /// <summary>The number of words in a text.</summary>
    public static int WordCount(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>The number of sentences in a text.</summary>
    public static int SentenceCountOf(string text) =>
        SentenceEnd.Split(text.Trim()).Count(sentence => sentence.Length > 0);

    /// <summary>
    /// Every fault <paramref name="text"/> has against <paramref name="surface"/>. <paramref name="isMapName"/>
    /// answers whether a token names an existing map; the board-slug shapes are checked without it.
    /// </summary>
    public static IReadOnlyList<WritingFault> Check(string text, TextSurface surface, Func<string, bool>? isMapName = null)
    {
        var faults = new List<WritingFault>();
        var prose = Prose(text);

        var words = WordCount(text);
        if (words > surface.Words) faults.Add(new(Length, $"{words} words, over {surface.Words}"));
        var sentences = SentenceCountOf(text);
        if (sentences > surface.Sentences) faults.Add(new(SentenceCount, $"{sentences} sentences, over {surface.Sentences}"));

        foreach (var (mark, characters) in MarkCharacters)
        {
            if ((surface.Forbidden & mark) == 0) continue;
            var read = mark == Marks.Backticks ? text : prose;
            foreach (var character in characters)
                if (read.Contains(character)) faults.Add(new(Mark, $"'{character}'"));
        }

        if (surface.Checks.HasFlag(PhraseChecks.Hedges))
            foreach (var hedge in Hedges)
                if (Regex.IsMatch(prose, $@"(?<![\w-]){Regex.Escape(hedge)}(?![\w-])", RegexOptions.IgnoreCase))
                    faults.Add(new(Hedge, hedge));

        if (surface.Checks.HasFlag(PhraseChecks.Contrast))
            foreach (var phrase in ContrastPhrases)
                foreach (Match match in phrase.Matches(prose)) faults.Add(new(Contrast, match.Value));

        if (surface.Checks.HasFlag(PhraseChecks.History))
            foreach (var phrase in HistoryPhrases)
                foreach (Match match in phrase.Matches(prose)) faults.Add(new(History, match.Value));

        if (surface.Checks.HasFlag(PhraseChecks.RetiredWords))
            foreach (var (name, term) in RetiredIn(prose))
                faults.Add(new(RetiredWord, $"'{name}', which the glossary calls '{term}'"));

        if (surface.Checks.HasFlag(PhraseChecks.CodeNames))
        {
            if (Regex.IsMatch(text, @"\b[A-Z]{1,3}\d+\b")) faults.Add(new(CodeName, "a rule id"));
            foreach (Match match in Regex.Matches(prose, @"\b[A-Z][a-z]+[A-Z]\w*")) faults.Add(new(CodeName, match.Value));
            if (text.Contains("/api", StringComparison.Ordinal) || text.Contains(".cs", StringComparison.Ordinal))
                faults.Add(new(CodeName, "an endpoint or a file"));
        }

        if (surface.Checks.HasFlag(PhraseChecks.MapNames))
            foreach (var name in MapNamesIn(text, isMapName)) faults.Add(new(MapName, name));

        if (surface.Checks.HasFlag(PhraseChecks.Reasons))
            foreach (var phrase in ReasonPhrases)
                foreach (Match match in phrase.Matches(prose)) faults.Add(new(Reason, match.Value.TrimStart(',', ';', ' ')));

        if (surface.Checks.HasFlag(PhraseChecks.Likeness))
            foreach (var phrase in LikenessPhrases)
                foreach (Match match in phrase.Matches(prose)) faults.Add(new(Likeness, match.Value));

        if (surface.Checks.HasFlag(PhraseChecks.TaskIds))
            foreach (Match match in TaskIdShape.Matches(text)) faults.Add(new(TaskId, match.Value));

        return faults;
    }

    /// <summary>
    /// Every map name in a text: a built board's slug wherever it stands, and, where
    /// <paramref name="isMapName"/> is given, a token it accepts that reads as a name, which is a code span or a
    /// <c>mode/name</c> path.
    /// </summary>
    public static IEnumerable<string> MapNamesIn(string text, Func<string, bool>? isMapName)
    {
        foreach (var slug in BoardSlugs)
            foreach (Match match in slug.Matches(text)) yield return match.Value;
        if (isMapName is null) yield break;
        foreach (Match match in Regex.Matches(text, @"`([a-z0-9_-]{3,})`|\b(?:ctw|dtcm|dtm|koth|tdm|mixed|arcade|blitz|ffa|rage)/([a-z0-9_]+)"))
        {
            var token = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
            if (isMapName(token)) yield return token;
        }
    }

    private static readonly List<(string Name, string Term)> RetiredNames = [.. Glossary.Terms
        .SelectMany(term => term.AlsoCalled.Select(name => (name, term.Term))).OrderByDescending(pair => pair.name.Length)];

    private static readonly List<string> TermsHoldingARetiredName = [.. Glossary.Terms.Select(term => term.Term)
        .Where(term => RetiredNames.Any(pair => !pair.Name.Equals(term, StringComparison.OrdinalIgnoreCase)
            && Regex.IsMatch(term, $@"(?<![\w-]){Regex.Escape(pair.Name)}(?![\w-])", RegexOptions.IgnoreCase)))
        .OrderByDescending(term => term.Length)];

    /// <summary>
    /// Every name the glossary retired that a text uses, singular or plural, with the term the glossary calls
    /// it. A term holding a retired name as a word ("team deathmatch" holds "deathmatch") is read as the term.
    /// </summary>
    public static IEnumerable<(string Name, string Term)> RetiredIn(string prose)
    {
        foreach (var term in TermsHoldingARetiredName)
            prose = Regex.Replace(prose, $@"(?<![\w-]){Regex.Escape(term)}(?![\w-])", " ", RegexOptions.IgnoreCase);
        foreach (var (name, term) in RetiredNames)
            if (Regex.IsMatch(prose, $@"(?<![\w-]){Regex.Escape(name)}(s|es)?(?![\w-])", RegexOptions.IgnoreCase))
                yield return (name, term);
    }
}
