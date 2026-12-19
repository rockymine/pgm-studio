#:project ../src/PgmStudio.Vocabulary/PgmStudio.Vocabulary.csproj
#:package Microsoft.CodeAnalysis.CSharp@4.14.0
// Holds markdown to the studio's writing rules: PgmStudio.Vocabulary.Writing, the same rules and surfaces the rule
// texts, the glossary and the screens are tested against. A prose paragraph is a DocParagraph; a list item, a table
// row and a heading are a DocFragment. A fenced block is skipped.
//
// The map-name rule applies to a file inside this repository: the studio names no existing map or built board. The
// task board, BACKLOG.md and TODO.md, is the exception, because a task may come from one map.
// Corpus names come from tools/PgmStudio.RoundTrip/corpus-goldens.json, and the boards built in a pgm-studio-mapgen
// clone beside this one from its maps/INDEX.md and specs/. A name that is also a word the studio's own source uses
// as a literal is left alone. A file in another repository, such as pgm-studio-mapgen, may name maps.
//
// A C#, JavaScript or Razor file is read for its comments: each docstring's summary and params, each block of
// line comments. A JSDoc block on an export, a class member or a declaration is its docstring. With --code a
// folder is read for *.cs, *.js and *.razor too, leaving out vendor/, and --changed <ref> holds the code to the comments on lines changed since
// the merge base with <ref>, which is how CI gates a pull request. A const string shaped like a rule id is skipped:
// its docstring is the rule's text in GET /api/rules, which RuleTextTests holds.
//
// Run:  dotnet run tools/code-check.cs [--gate] [--summary] [--only rule,rule] [--code] [--changed <ref>] [path ...]
//       dotnet run tools/code-check.cs --rules
//       dotnet run tools/code-check.cs --geometry [--gate] [--only rule,rule] [--baseline <file>] [--write-baseline <file>] [path ...]
//       dotnet run tools/code-check.cs --preserved <before> <after>
// A path is a file or a folder, read for *.md. Without --gate it reports and exits 0; with it, any fault exits 1.
// --only holds the run to the named rules (--rules lists them), so a repository can gate a rule at a time.
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using PgmStudio.Vocabulary;

var studioRoot = Path.GetFullPath(Path.Combine(AppContext.GetData("EntryPointFileDirectoryPath") as string
    ?? Directory.GetCurrentDirectory(), ".."));

if (args.Contains("--rules"))
{
    foreach (var rule in Writing.Rules.Concat(GeometryLayer.Rules)) Console.WriteLine($"{rule.Id,-18} {rule.Says}");
    Console.WriteLine();
    foreach (var surface in TextSurfaces.All)
        Console.WriteLine($"{surface.Name,-20} words {Limit(surface.Words),-4} sentences {Limit(surface.Sentences),-4} "
                          + $"marks [{surface.Forbidden}] checks [{surface.Checks}]");
    return 0;
}

if (args.Contains("--geometry")) return GeometryScan.Run(studioRoot, args);

if (args.Contains("--preserved"))
{
    var at = Array.IndexOf(args, "--preserved");
    return Preserved(args[at + 1], args[at + 2]) ? 0 : 1;
}

var gate = args.Contains("--gate");
var onlyAt = Array.IndexOf(args, "--only");
var only = onlyAt >= 0 ? args[onlyAt + 1].Split(',').ToHashSet() : null;
var summaryOnly = args.Contains("--summary");
var readCode = args.Contains("--code");
var changedAt = Array.IndexOf(args, "--changed");
var valueAt = new HashSet<int> { onlyAt + 1, changedAt + 1 };
var paths = args.Where((arg, index) => !arg.StartsWith("--", StringComparison.Ordinal) && !valueAt.Contains(index)).ToList();
if (paths.Count == 0) paths.Add(Directory.GetCurrentDirectory());

var files = paths.SelectMany(path => Directory.Exists(path)
        ? Directory.EnumerateFiles(path, "*.*", SearchOption.AllDirectories)
            .Where(file => file.EndsWith(".md", StringComparison.Ordinal) || (readCode && IsCode(file)))
            .Where(file => !file.Contains("/node_modules/") && !file.Contains("/bin/") && !file.Contains("/obj/") && !file.Contains("/vendor/"))
        : [path])
    .Select(Path.GetFullPath).Distinct().Order().ToList();
var codeFiles = files.Where(IsCode).ToList();
var comments = codeFiles.ToDictionary(file => file, file => file.EndsWith(".cs", StringComparison.Ordinal)
    ? CodeComments.Read(File.ReadAllText(file)) : ScriptComments.Read(File.ReadAllText(file), file.EndsWith(".razor", StringComparison.Ordinal)));
var changed = changedAt >= 0 ? ChangedLines(args[changedAt + 1], codeFiles) : null;
var shingles = CodeComments.ShingleOwners(comments);

// The task board may name the map a task came from, so the agent that takes the task can look at the cause.
HashSet<string> boardFiles = ["BACKLOG.md", "TODO.md"];
var mapNames = new Lazy<Func<string, bool>>(LoadMapNames);
var totals = new Dictionary<string, int>();
var faulty = 0;

foreach (var file in files)
{
    var inStudio = file.StartsWith(studioRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    var namesMaps = !inStudio || boardFiles.Contains(Path.GetRelativePath(studioRoot, file));
    var faults = new List<(int Line, CheckFault Fault)>();
    if (comments.TryGetValue(file, out var fileComments))
    {
        foreach (var comment in fileComments)
        {
            if (changed is not null && !comment.Lines.Any(line => changed.GetValueOrDefault(file)?.Contains(line) == true)) continue;
            foreach (var fault in CodeComments.Faults(comment, file, shingles))
                if (only is null || only.Contains(fault.Rule.Id)) faults.Add((comment.Line, fault));
        }
    }
    else
    foreach (var (line, text, isParagraph) in Blocks(File.ReadAllText(file)))
    {
        var surface = isParagraph ? TextSurfaces.DocParagraph : TextSurfaces.DocFragment;
        foreach (var fault in Writing.Check(text, surface, namesMaps ? null : mapNames.Value))
            if ((!namesMaps || fault.Rule != Writing.MapName) && (only is null || only.Contains(fault.Rule.Id)))
                faults.Add((line, fault));
    }
    if (faults.Count == 0) continue;
    faulty++;
    var shown = Path.GetRelativePath(Directory.GetCurrentDirectory(), file);
    var counts = faults.GroupBy(fault => fault.Fault.Rule.Id).ToDictionary(group => group.Key, group => group.Count());
    foreach (var (rule, count) in counts) totals[rule] = totals.GetValueOrDefault(rule) + count;
    Console.WriteLine($"{shown}: {faults.Count} fault(s): " + string.Join(", ", counts.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} {pair.Value}")));
    if (summaryOnly) continue;
    foreach (var (line, fault) in faults) Console.WriteLine($"  {line,5}  {fault}");
}

Console.WriteLine();
Console.WriteLine($"{files.Count} file(s), {faulty} with faults: "
                  + (totals.Count == 0 ? "none" : string.Join(", ", totals.OrderByDescending(pair => pair.Value).Select(pair => $"{pair.Key} {pair.Value}"))));
return gate && totals.Count > 0 ? 1 : 0;

static string Limit(int value) => value == int.MaxValue ? "-" : value.ToString();

static bool IsCode(string file) =>
    file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".js", StringComparison.Ordinal) || file.EndsWith(".razor", StringComparison.Ordinal);

// The lines each file gained or changed since the merge base with the given ref, working tree included.
static Dictionary<string, HashSet<int>> ChangedLines(string reference, IReadOnlyList<string> files)
{
    string Git(params string[] arguments)
    {
        var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var git = Process.Start(start)!;
        var output = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        if (git.ExitCode != 0) throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed");
        return output;
    }
    var top = Git("rev-parse", "--show-toplevel").Trim();
    var mergeBase = Git("merge-base", reference, "HEAD").Trim();
    var changed = new Dictionary<string, HashSet<int>>();
    string? current = null;
    foreach (var line in Git("diff", "-U0", "--no-color", "--no-ext-diff", mergeBase, "--", "*.cs", "*.js", "*.razor").Split('\n'))
    {
        if (line.StartsWith("+++ ", StringComparison.Ordinal))
            current = line == "+++ /dev/null" ? null : Path.GetFullPath(Path.Combine(top, line[6..]));
        else if (current is not null && line.StartsWith("@@", StringComparison.Ordinal))
        {
            var hunk = Regex.Match(line, @"\+(\d+)(?:,(\d+))?");
            var first = int.Parse(hunk.Groups[1].Value);
            var count = hunk.Groups[2].Success ? int.Parse(hunk.Groups[2].Value) : 1;
            if (!changed.TryGetValue(current, out var set)) changed[current] = set = [];
            for (var number = first; number < first + count; number++) set.Add(number);
        }
    }
    foreach (var untracked in Git("ls-files", "--others", "--exclude-standard", "--", "*.cs", "*.js", "*.razor").Split('\n', StringSplitOptions.RemoveEmptyEntries))
    {
        var path = Path.GetFullPath(Path.Combine(top, untracked));
        changed[path] = [.. Enumerable.Range(1, File.ReadAllLines(path).Length + 1)];
    }
    return changed;
}

// Every block of a markdown file outside a fenced block, with the line it starts on and whether it is a prose
// paragraph. A list item, a table row, a heading and a quote are each read alone as a fragment.
static IEnumerable<(int Line, string Text, bool IsParagraph)> Blocks(string markdown)
{
    var lines = markdown.Split('\n');
    var fenced = false;
    var paragraph = new List<string>();
    var start = 0;
    for (var index = 0; index <= lines.Length; index++)
    {
        var line = index < lines.Length ? lines[index].TrimEnd('\r') : "";
        var trimmed = line.TrimStart();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            fenced = !fenced;
            if (paragraph.Count > 0) { yield return (start + 1, string.Join(' ', paragraph), true); paragraph.Clear(); }
            continue;
        }
        if (fenced) continue;
        var fragment = Regex.IsMatch(trimmed, @"^(#|\||>|[-*+] |\d+[.)] )") || line.StartsWith("    ", StringComparison.Ordinal);
        if (trimmed.Length == 0 || fragment)
        {
            if (paragraph.Count > 0) { yield return (start + 1, string.Join(' ', paragraph), true); paragraph.Clear(); }
            if (fragment && !line.StartsWith("    ", StringComparison.Ordinal)) yield return (index + 1, trimmed, false);
            continue;
        }
        if (paragraph.Count == 0) start = index;
        paragraph.Add(trimmed);
    }
}

// A token names a corpus map when the corpus has a map of that name and the studio's source does not use the
// token as a literal of its own, which is what keeps drop, decay and canopy out of the list.
Func<string, bool> LoadMapNames()
{
    var goldens = Path.Combine(studioRoot, "tools", "PgmStudio.RoundTrip", "corpus-goldens.json");
    if (!File.Exists(goldens)) return _ => false;
    using var document = JsonDocument.Parse(File.ReadAllText(goldens));
    var corpus = document.RootElement.GetProperty("maps").EnumerateObject().Select(map => map.Name).ToHashSet();
    var mapgen = Path.Combine(studioRoot, "..", "pgm-studio-mapgen");
    if (Directory.Exists(mapgen))
    {
        foreach (Match row in Regex.Matches(File.ReadAllText(Path.Combine(mapgen, "maps", "INDEX.md")),
                     @"^\| `[a-z]+/([a-z0-9_]+)` \| `(?:[^`]*/)?([^`/]+)`", RegexOptions.Multiline))
        {
            corpus.Add(row.Groups[1].Value);
            corpus.Add(row.Groups[2].Value.Replace('-', '_'));
        }
        foreach (var spec in Directory.EnumerateDirectories(Path.Combine(mapgen, "specs")))
            corpus.Add(Path.GetFileName(spec).Replace('-', '_'));
    }
    var own = new HashSet<string>();
    foreach (var source in Directory.EnumerateFiles(Path.Combine(studioRoot, "src"), "*.*", SearchOption.AllDirectories)
                 .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".js", StringComparison.Ordinal)
                                || file.EndsWith(".razor", StringComparison.Ordinal))
                 .Where(file => !file.Contains("/bin/") && !file.Contains("/obj/")))
        foreach (Match literal in Regex.Matches(File.ReadAllText(source), @"[""']([a-z0-9_-]{3,})[""']"))
            own.Add(literal.Groups[1].Value);
    return token => corpus.Contains(token.Replace('-', '_')) && !own.Contains(token);
}

// True where the after-text still holds every word of the before-text's prose. A restructuring pass moves
// sentences between paragraphs, so the comparison is over the bag of words and names every word that was lost.
static bool Preserved(string before, string after)
{
    Dictionary<string, int> Bag(string path) => Blocks(File.ReadAllText(path))
        .SelectMany(block => Regex.Matches(Regex.Replace(block.Text.ToLowerInvariant(), @"[*_`]", ""), "[a-z0-9]+"))
        .GroupBy(match => match.Value).ToDictionary(group => group.Key, group => group.Count());
    var was = Bag(before);
    var now = Bag(after);
    var lost = was.Select(pair => (Word: pair.Key, Count: pair.Value - now.GetValueOrDefault(pair.Key)))
        .Where(pair => pair.Count > 0).OrderByDescending(pair => pair.Count).ToList();
    if (lost.Count > 0)
    {
        Console.WriteLine($"LOST {lost.Sum(pair => pair.Count)} word(s): "
                          + string.Join(", ", lost.Take(25).Select(pair => $"{pair.Word} x{pair.Count}")));
        return false;
    }
    Console.WriteLine($"preserved: {was.Count} distinct words, none lost");
    return true;
}

// One comment in a C# file: a docstring or a block of line comments, with the lines it covers.
sealed record CodeComment(int Line, IReadOnlyList<int> Lines, CommentKind Kind, IReadOnlyList<(TextSurface Surface, string Text)> Parts,
    bool IsPrivate, bool HasParagraphs, int CodeLines, string Words);

enum CommentKind { TypeDoc, MemberDoc, LineComment }

static class CodeComments
{
    private static readonly Regex RuleIdShape = new(@"^[A-Z]{1,3}(?:-[A-Z]+|[0-9]+)$");

    private static readonly Regex ToolDirective = new(@"^(?:<auto-generated|ReSharper |language=|prettier-ignore|noinspection)");

    private const int ShingleWords = 10;

    // Every docstring and every line-comment block the source holds, in order.
    public static List<CodeComment> Read(string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var root = tree.GetRoot();
        int LineOf(int position) => tree.GetLineSpan(new Microsoft.CodeAnalysis.Text.TextSpan(position, 0)).StartLinePosition.Line + 1;
        var found = new List<CodeComment>();

        foreach (var member in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
        {
            var doc = member.GetLeadingTrivia().Select(trivia => trivia.GetStructure()).OfType<DocumentationCommentTriviaSyntax>().FirstOrDefault();
            if (doc is null || IsRuleConstant(member)) continue;
            var isType = member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax;
            var parts = new List<(TextSurface, string)>();
            var paragraphs = false;
            foreach (var element in doc.Content.OfType<XmlElementSyntax>())
            {
                var name = element.StartTag.Name.ToString();
                if (name == "remarks") paragraphs = true;
                if (element.DescendantNodes().OfType<XmlElementSyntax>().Any(inner => inner.StartTag.Name.ToString() == "para")) paragraphs = true;
                var surface = name switch
                {
                    "summary" => isType ? TextSurfaces.CodeTypeSummary : TextSurfaces.CodeMemberSummary,
                    "param" or "typeparam" or "returns" => TextSurfaces.CodeParam,
                    _ => null,
                };
                if (surface is not null) parts.Add((surface, Text(element)));
            }
            var first = LineOf(doc.SpanStart);
            var last = LineOf(doc.Span.End - 1);
            var codeLines = isType ? 0 : LineOf(member.Span.End) - LineOf(member.SpanStart) + 1;
            found.Add(new(first, [.. Enumerable.Range(first, last - first + 1), LineOf(member.SpanStart)],
                isType ? CommentKind.TypeDoc : CommentKind.MemberDoc, parts, IsPrivate(member), paragraphs, codeLines,
                string.Join(' ', parts.Select(part => part.Item2))));
        }

        var block = new List<(int Line, string Text)>();
        void Close()
        {
            if (block.Count == 0) return;
            var text = string.Join(' ', block.Select(entry => entry.Text)).Trim();
            if (text.Length > 0 && !ToolDirective.IsMatch(text))
                found.Add(new(block[0].Line, [.. block.Select(entry => entry.Line)], CommentKind.LineComment,
                    [(TextSurfaces.CodeLineComment, text)], false, false, 0, text));
            block.Clear();
        }
        foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: false))
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && !trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)) continue;
            var line = LineOf(trivia.SpanStart);
            var ownLine = trivia.Token.GetAllTrivia().Any() && source.LastIndexOf('\n', Math.Max(0, trivia.SpanStart - 1)) is var start
                && source[(start + 1)..trivia.SpanStart].Trim().Length == 0;
            if (block.Count > 0 && (!ownLine || block[^1].Line != line - 1)) Close();
            var text = trivia.ToString();
            text = text.StartsWith("//", StringComparison.Ordinal) ? text[2..] : text.Trim('/', '*');
            block.Add((line, Regex.Replace(text, @"[─━═]+", " ").Trim()));
            if (!ownLine) Close();
        }
        Close();
        return [.. found.OrderBy(comment => comment.Line)];
    }

    // The faults one comment has: its shape first, then the writing rules of each part.
    public static IEnumerable<CheckFault> Faults(CodeComment comment, string file, IReadOnlyDictionary<string, HashSet<string>> shingles)
    {
        if (comment.IsPrivate)
        {
            yield return new(Writing.PrivateDoc, "a docstring on a private member");
            yield break;
        }
        if (comment.Kind == CommentKind.LineComment && !Writing.ForeignSource.IsMatch(comment.Words))
            yield return new(Writing.Foreign, Excerpt(comment.Words));
        if (comment.HasParagraphs) yield return new(Writing.Paragraphs, "a para or a remarks");
        var docLines = comment.Lines.Count - 1;
        if (comment.Kind == CommentKind.MemberDoc && docLines > comment.CodeLines)
            yield return new(Writing.LongerThanCode, $"{docLines} lines over {comment.CodeLines} of code");
        foreach (var (surface, text) in comment.Parts)
            foreach (var fault in Writing.Check(text, surface))
                yield return fault;
        foreach (var shingle in Shingles(comment.Words))
            if (shingles.TryGetValue(shingle, out var owners) && owners.Any(owner => owner != file))
            {
                yield return new(Writing.Repeated, $"'{shingle}' also in {Path.GetFileName(owners.First(owner => owner != file))}");
                break;
            }
    }

    // Which files hold each ten-word run of comment text.
    public static Dictionary<string, HashSet<string>> ShingleOwners(IReadOnlyDictionary<string, List<CodeComment>> comments)
    {
        var owners = new Dictionary<string, HashSet<string>>();
        foreach (var (file, list) in comments)
            foreach (var comment in list.Where(comment => !comment.IsPrivate))
                foreach (var shingle in Shingles(comment.Words))
                {
                    if (!owners.TryGetValue(shingle, out var set)) owners[shingle] = set = [];
                    set.Add(file);
                }
        return owners;
    }

    public static IEnumerable<string> Shingles(string text)
    {
        var words = Regex.Matches(Writing.Prose(text).ToLowerInvariant(), "[a-z']+").Select(match => match.Value).ToList();
        for (var index = 0; index + ShingleWords <= words.Count; index++)
            yield return string.Join(' ', words.Skip(index).Take(ShingleWords));
    }

    public static string Excerpt(string text) => text.Length <= 60 ? text : text[..57] + "...";

    // An element's text: a cref as its last name, code in backticks, every run of space as one.
    private static string Text(XmlElementSyntax element)
    {
        var text = new System.Text.StringBuilder();
        foreach (var node in element.Content)
            Append(node, text);
        return Regex.Replace(text.ToString(), @"\s+", " ").Trim();
    }

    private static void Append(XmlNodeSyntax node, System.Text.StringBuilder text)
    {
        switch (node)
        {
            case XmlTextSyntax run:
                foreach (var token in run.TextTokens)
                    text.Append(token.IsKind(SyntaxKind.XmlTextLiteralNewLineToken) ? " " : token.Text);
                break;
            case XmlEmptyElementSyntax empty:
                var cref = empty.Attributes.OfType<XmlCrefAttributeSyntax>().FirstOrDefault();
                var name = empty.Attributes.OfType<XmlNameAttributeSyntax>().FirstOrDefault();
                if (cref is not null) text.Append(' ').Append(cref.Cref.ToString().Split('(')[0].Split('.')[^1]).Append(' ');
                else if (name is not null) text.Append(' ').Append(name.Identifier).Append(' ');
                break;
            case XmlElementSyntax inner when inner.StartTag.Name.ToString() is "c" or "code":
                text.Append(" `").Append(string.Concat(inner.Content.Select(part => part.ToString())).Replace("`", "")).Append("` ");
                break;
            case XmlElementSyntax inner:
                foreach (var part in inner.Content) Append(part, text);
                break;
        }
    }

    private static bool IsRuleConstant(MemberDeclarationSyntax member) =>
        member is FieldDeclarationSyntax field && field.Modifiers.Any(SyntaxKind.ConstKeyword)
        && field.Declaration.Variables.Any(variable => variable.Initializer?.Value is LiteralExpressionSyntax literal
            && literal.Token.Value is string id && RuleIdShape.IsMatch(id));

    // A member with no access modifier is private, except in an interface or an enum.
    private static bool IsPrivate(MemberDeclarationSyntax member)
    {
        if (member is EnumMemberDeclarationSyntax || member.Parent is InterfaceDeclarationSyntax) return false;
        var modifiers = member.Modifiers;
        if (modifiers.Any(SyntaxKind.PublicKeyword) || modifiers.Any(SyntaxKind.InternalKeyword)) return false;
        if (modifiers.Any(SyntaxKind.ProtectedKeyword)) return modifiers.Any(SyntaxKind.PrivateKeyword);
        if (member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax && member.Parent is not TypeDeclarationSyntax) return false;
        return true;
    }
}

// The comments of a JavaScript file, or of a Razor file's markup and code: JSDoc blocks on declarations as
// docstrings, everything else as line comments.
static class ScriptComments
{
    private static readonly Regex Declaration = new(
        @"^\s*(?:export\s+(?:default\s+)?)?(?:async\s+)?(?:function\*?\s+[#\w$]+|class\s+\w+|const\s+\w+|let\s+\w+|var\s+\w+|(?:static\s+)?(?:get\s+|set\s+)?#?[\w$]+\s*\(|#?[\w$]+\s*=)");

    public static List<CodeComment> Read(string source, bool razor)
    {
        var found = new List<CodeComment>();
        var lineStarts = new List<int> { 0 };
        for (var index = 0; index < source.Length; index++) if (source[index] == '\n') lineStarts.Add(index + 1);
        int LineOf(int position) { var at = lineStarts.BinarySearch(position); return (at >= 0 ? at : ~at - 1) + 1; }
        var lines = source.Split('\n');

        var block = new List<(int Line, string Text)>();
        void Close()
        {
            if (block.Count == 0) return;
            var text = string.Join(' ', block.Select(entry => entry.Text)).Trim();
            if (text.Length > 0)
                found.Add(new(block[0].Line, [.. block.Select(entry => entry.Line)], CommentKind.LineComment,
                    [(TextSurfaces.CodeLineComment, text)], false, false, 0, text));
            block.Clear();
        }

        foreach (var (start, end, kind) in Scan(source, razor))
        {
            var line = LineOf(start);
            var raw = source[start..end];
            var ownLine = source[lineStarts[line - 1]..start].Trim().Length == 0;
            if (kind == "doc")
            {
                Close();
                var last = LineOf(end - 1);
                var next = Enumerable.Range(last, Math.Max(0, lines.Length - last)).FirstOrDefault(number => lines[number].Trim().Length > 0, -1);
                var body = Regex.Replace(raw[3..^2], @"(?m)^\s*\* ?", "");
                if (next >= 0 && Declaration.IsMatch(lines[next]))
                {
                    found.Add(Doc(line, last, next + 1, lines, body));
                    continue;
                }
                raw = "/*" + raw[3..];
            }
            var text = raw.StartsWith("//", StringComparison.Ordinal) ? raw[2..]
                : raw.StartsWith("@*", StringComparison.Ordinal) ? raw[2..^2]
                : raw.StartsWith("<!--", StringComparison.Ordinal) ? raw[4..^3]
                : raw[2..^2];
            text = Regex.Replace(Regex.Replace(text, @"(?m)^\s*\* ?", ""), @"[─━═]+", " ");
            if (block.Count > 0 && (!ownLine || block[^1].Line != line - 1 || kind != "line")) Close();
            block.Add((line, Regex.Replace(text, @"\s+", " ").Trim()));
            if (!ownLine || kind != "line") Close();
        }
        Close();
        return [.. found.OrderBy(comment => comment.Line)];
    }

    // A JSDoc block on the declaration at line declarationLine: its description and each @param or @returns.
    private static CodeComment Doc(int first, int last, int declarationLine, string[] lines, string body)
    {
        var tagAt = Regex.Match(body, @"(?m)^\s*@\w");
        var description = (tagAt.Success ? body[..tagAt.Index] : body).Trim();
        var isType = Regex.IsMatch(lines[declarationLine - 1], @"\bclass\s+\w+");
        var parts = new List<(TextSurface, string)>
        {
            (isType ? TextSurfaces.CodeTypeSummary : TextSurfaces.CodeMemberSummary, Regex.Replace(description, @"\s+", " ")),
        };
        if (tagAt.Success)
            foreach (Match tag in Regex.Matches(body[tagAt.Index..], @"@(?:param|returns?)\s+(?:\{[^}]*\}\s*)?(?:\[?[\w.$]+\]?\s*)?-?\s*([^@]*)"))
                if (tag.Groups[1].Value.Trim().Length > 0) parts.Add((TextSurfaces.CodeParam, Regex.Replace(tag.Groups[1].Value, @"\s+", " ").Trim()));
        var declaration = lines[declarationLine - 1];
        var isPrivate = Regex.IsMatch(declaration, @"^\s*(?:static\s+)?#") || Regex.IsMatch(declaration, @"^(?:async\s+)?function\b|^(?:const|let|var)\s");
        var depth = 0;
        var end = declarationLine;
        for (var number = declarationLine; number <= lines.Length; number++)
        {
            var code = Regex.Replace(lines[number - 1], @"//.*$|""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|`(?:\\.|[^`\\])*`", "");
            depth += code.Count(character => character is '{' or '(' or '[') - code.Count(character => character is '}' or ')' or ']');
            end = number;
            if (depth <= 0 && (code.TrimEnd().EndsWith(';') || code.TrimEnd().EndsWith('}') || code.TrimEnd().EndsWith(',') || depth < 0 || number > declarationLine)) break;
        }
        return new(first, [.. Enumerable.Range(first, last - first + 1), declarationLine], isType ? CommentKind.TypeDoc : CommentKind.MemberDoc,
            parts, isPrivate, Regex.IsMatch(description, @"\n\s*\n"), end - declarationLine + 1, string.Join(' ', parts.Select(part => part.Item2)));
    }

    // Every comment's span and kind ("doc", "line" or "block"), skipping strings, templates and regex literals.
    private static IEnumerable<(int Start, int End, string Kind)> Scan(string source, bool razor)
    {
        var index = 0;
        var previous = '\n';
        while (index < source.Length)
        {
            var character = source[index];
            var next = index + 1 < source.Length ? source[index + 1] : '\0';
            if (razor && character == '@' && next == '*')
            {
                var close = source.IndexOf("*@", index + 2, StringComparison.Ordinal);
                var end = close < 0 ? source.Length : close + 2;
                yield return (index, end, "block");
                index = end;
                continue;
            }
            if (razor && source.AsSpan(index).StartsWith("<!--"))
            {
                var close = source.IndexOf("-->", index + 4, StringComparison.Ordinal);
                var end = close < 0 ? source.Length : close + 3;
                yield return (index, end, "block");
                index = end;
                continue;
            }
            var lineStart = source.LastIndexOf('\n', Math.Max(0, index - 1)) + 1;
            var atLineStart = index == 0 || source[lineStart..index].Trim().Length == 0;
            if (character == '/' && next == '/' && (!razor || atLineStart))
            {
                var end = source.IndexOf('\n', index);
                if (end < 0) end = source.Length;
                yield return (index, end, "line");
                index = end;
                continue;
            }
            if (character == '/' && next == '*' && (!razor || atLineStart))
            {
                var close = source.IndexOf("*/", index + 2, StringComparison.Ordinal);
                var end = close < 0 ? source.Length : close + 2;
                yield return (index, end, source.AsSpan(index).StartsWith("/**") && !source.AsSpan(index).StartsWith("/**/") ? "doc" : "block");
                index = end;
                continue;
            }
            if (character is '"' or '\'' or '`' && !(razor && character == '\''))
            {
                index++;
                while (index < source.Length && source[index] != character)
                {
                    if (source[index] == '\\') index++;
                    else if (character != '`' && source[index] == '\n') break;
                    index++;
                }
                index++;
                previous = character;
                continue;
            }
            if (!razor && character == '/' && "(,=:[!&|?{};+-*%<>~^\n".Contains(previous))
            {
                index++;
                var inClass = false;
                while (index < source.Length && source[index] != '\n' && (source[index] != '/' || inClass))
                {
                    if (source[index] == '\\') index++;
                    else if (source[index] == '[') inClass = true;
                    else if (source[index] == ']') inClass = false;
                    index++;
                }
                index++;
                previous = 'x';
                continue;
            }
            if (!char.IsWhiteSpace(character) || character == '\n') previous = character;
            index++;
        }
    }
}

// Holds C# and JavaScript to PgmStudio.Vocabulary.GeometryLayer: a geometric answer is asked of PgmStudio.Geom. C# is
// read with Roslyn's syntax tree alone, JavaScript line by line. A hit is keyed by file, rule and the member that holds
// it, so a baseline survives lines moving, and a look-alike that calls the Geom method it resembles is a caller. With
// --baseline a run fails on any key counted above the baseline, and on a
// baseline key counted above the run, so the baseline only shrinks; --write-baseline rewrites it from the run.
static class GeometryScan
{
    sealed record Hit(string File, int Line, CheckRule Rule, string Member, string Excerpt)
    {
        public string Key => $"{File}\t{Rule.Id}\t{Member}";
    }

    static readonly HashSet<string> TrigNames = ["Sin", "Cos", "Tan", "Asin", "Acos", "Atan", "Atan2", "Sqrt", "Hypot", "SinCos"];
    static readonly HashSet<string> SymmetryMembers =
        ["Point", "Cell", "ApplyCell", "Apply", "ApplyRect", "Rect", "CellRect", "Image", "SelfImage", "ImageEdge", "Reverses",
         "RotatePoint", "ReflectPoint", "OrbitAxes", "Order", "Reflects", "Inverse", "Normal"];
    static readonly HashSet<string> ObjectMembers = ["Equals", "GetHashCode", "ToString", "CompareTo", "Deconstruct"];
    static readonly Regex Axis = new(@"^(d?[xzuv]|[XZ]|D[xz]|d[XZ]|[\w.]*\.(X|Z|Dx|Dz))$");
    static readonly Regex AxisWord = new(@"\b([xz]|[XZ]|[Mm]in[XZ]|[Mm]ax[XZ]|Last[XZ]|\w?[xz][01])\b");
    static readonly Regex Coordinate = new(@"^(?:[\w.]*\.)?(x|z|dx|dz|X|Z|Dx|Dz|MinX|MaxX|MinZ|MaxZ|LastX|LastZ|minX|maxX|minZ|maxZ|\w?[xzXZ][012]|cx|cz|U|V|u|v)$");
    static readonly HashSet<SyntaxKind> Arithmetic =
        [SyntaxKind.AddExpression, SyntaxKind.SubtractExpression, SyntaxKind.MultiplyExpression, SyntaxKind.DivideExpression,
         SyntaxKind.ModuloExpression, SyntaxKind.LessThanExpression, SyntaxKind.LessThanOrEqualExpression,
         SyntaxKind.GreaterThanExpression, SyntaxKind.GreaterThanOrEqualExpression];

    public static int Run(string studioRoot, string[] args)
    {
        string? Value(string flag) => Array.IndexOf(args, flag) is var at and >= 0 ? args[at + 1] : null;
        var gate = args.Contains("--gate");
        var only = Value("--only")?.Split(',').ToHashSet();
        var baselinePath = Value("--baseline");
        var writePath = Value("--write-baseline");
        var valueAt = new[] { "--only", "--baseline", "--write-baseline" }.Select(flag => Array.IndexOf(args, flag) + 1).ToHashSet();
        var paths = args.Where((arg, index) => !arg.StartsWith("--", StringComparison.Ordinal) && !valueAt.Contains(index)).ToList();
        if (paths.Count == 0) paths.Add(Path.Combine(studioRoot, "src"));

        string Relative(string file) => Path.GetRelativePath(studioRoot, file).Replace('\\', '/');
        bool Exempt(string relative) => GeometryLayer.Exempt.Any(prefix => relative.StartsWith(prefix, StringComparison.Ordinal));
        var files = paths.SelectMany(path => Directory.Exists(path)
                ? Directory.EnumerateFiles(path, "*.*", SearchOption.AllDirectories) : [path])
            .Where(file => file.EndsWith(".cs", StringComparison.Ordinal) || file.EndsWith(".js", StringComparison.Ordinal))
            .Where(file => !file.Contains("/bin/") && !file.Contains("/obj/") && !file.Contains("/vendor/") && !file.Contains("/node_modules/"))
            .Select(Path.GetFullPath).Distinct().Order()
            .Where(file => !Exempt(Relative(file))).ToList();

        var signatures = GeomSignatures(Path.Combine(studioRoot, "src", "PgmStudio.Geom"), out var geomTypes);
        var hits = new List<Hit>();
        foreach (var file in files)
        {
            var relative = Relative(file);
            var found = file.EndsWith(".cs", StringComparison.Ordinal)
                ? CSharp(relative, File.ReadAllText(file), signatures, geomTypes)
                : Script(relative, File.ReadAllLines(file));
            hits.AddRange(found.Where(hit => only is null || only.Contains(hit.Rule.Id)));
        }

        var counts = hits.GroupBy(hit => hit.Key).ToDictionary(group => group.Key, group => group.Count());
        if (writePath is not null)
        {
            File.WriteAllLines(writePath, new[] { "# file\trule\tmember\tcount: written by dotnet run tools/code-check.cs --geometry --write-baseline" }
                .Concat(counts.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}\t{pair.Value}")));
            Console.WriteLine($"{counts.Count} key(s), {hits.Count} hit(s) written to {writePath}");
            return 0;
        }

        var baseline = baselinePath is null ? new Dictionary<string, int>() : File.ReadAllLines(baselinePath)
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split('\t'))
            .Where(parts => only is null || only.Contains(parts[1]))
            .ToDictionary(parts => string.Join('\t', parts[..3]), parts => int.Parse(parts[3]));
        var fresh = hits.GroupBy(hit => hit.Key).Where(group => group.Count() > baseline.GetValueOrDefault(group.Key)).ToList();
        foreach (var group in fresh)
        {
            var allowed = baseline.GetValueOrDefault(group.Key);
            Console.WriteLine($"{group.First().File}: {group.Count()} {group.First().Rule.Id} in {group.First().Member}"
                              + (allowed > 0 ? $", {allowed} allowed by the baseline" : ""));
            foreach (var hit in group) Console.WriteLine($"  {hit.Line,5}  {hit.Rule.Id}: {hit.Excerpt}");
        }
        var stale = baseline.Where(pair => counts.GetValueOrDefault(pair.Key) < pair.Value).ToList();
        foreach (var (key, allowed) in stale)
            Console.WriteLine($"baseline: {key.Replace('\t', ' ')} allows {allowed} and the code has {counts.GetValueOrDefault(key)}; lower the line");

        var byRule = hits.GroupBy(hit => hit.Rule.Id).OrderByDescending(group => group.Count()).Select(group => $"{group.Key} {group.Count()}");
        Console.WriteLine();
        Console.WriteLine($"{files.Count} file(s), {hits.Count} hit(s): {string.Join(", ", byRule)}");
        if (baselinePath is not null)
            Console.WriteLine($"{fresh.Sum(group => group.Count() - baseline.GetValueOrDefault(group.Key))} new against the baseline, {stale.Count} baseline line(s) to lower");
        var failing = fresh.Any(group => GeometryLayer.Gated.Contains(group.First().Rule.Id))
                      || stale.Any(pair => GeometryLayer.Gated.Contains(pair.Key.Split('\t')[1]));
        return gate && failing ? 1 : 0;
    }

    static Dictionary<string, List<string>> GeomSignatures(string geomRoot, out HashSet<string> geomTypes)
    {
        var trees = Directory.EnumerateFiles(geomRoot, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains("/obj/") && !file.Contains("/bin/"))
            .Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file))).ToList();
        geomTypes = [.. trees.SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>()).Select(type => type.Identifier.Text)];
        var types = geomTypes;
        var signatures = new Dictionary<string, List<string>>();
        foreach (var method in trees.SelectMany(tree => tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()))
        {
            if (!method.Modifiers.Any(SyntaxKind.PublicKeyword) && !method.Modifiers.Any(SyntaxKind.InternalKeyword)) continue;
            if (method.ParameterList.Parameters.Count == 0 || ObjectMembers.Contains(method.Identifier.Text)) continue;
            var key = Signature(method);
            if (!NamesGeom(key, types)) continue;
            var owner = (method.Parent as BaseTypeDeclarationSyntax)?.Identifier.Text;
            if (!signatures.TryGetValue(key, out var names)) signatures[key] = names = [];
            names.Add($"{owner}.{method.Identifier.Text}");
        }
        return signatures;
    }

    static string Signature(MethodDeclarationSyntax method)
    {
        static string Type(TypeSyntax? type) => type is null ? "?" : Regex.Replace(type.ToString(), @"\s+|\?", "");
        var parameters = method.ParameterList.Parameters
            .Select(parameter => Type(parameter.Type)).Order(StringComparer.Ordinal);
        return $"{string.Join(",", parameters)}->{Type(method.ReturnType)}";
    }

    static bool NamesGeom(string signature, HashSet<string> geomTypes) =>
        Regex.Matches(signature, @"\w+").Any(word => geomTypes.Contains(word.Value));

    static string MemberOf(SyntaxNode node)
    {
        var type = node.Ancestors().OfType<BaseTypeDeclarationSyntax>().FirstOrDefault()?.Identifier.Text ?? "-";
        var member = node.AncestorsAndSelf().Select(ancestor => ancestor switch
        {
            MethodDeclarationSyntax method => method.Identifier.Text,
            ConstructorDeclarationSyntax => ".ctor",
            PropertyDeclarationSyntax property => property.Identifier.Text,
            FieldDeclarationSyntax field => field.Declaration.Variables.First().Identifier.Text,
            OperatorDeclarationSyntax => "operator",
            _ => null,
        }).FirstOrDefault(name => name is not null);
        return member is null ? type : $"{type}.{member}";
    }

    static IEnumerable<Hit> CSharp(string file, string text, Dictionary<string, List<string>> signatures, HashSet<string> geomTypes)
    {
        var root = CSharpSyntaxTree.ParseText(text).GetRoot();
        Hit At(SyntaxNode node, CheckRule rule, string excerpt) =>
            new(file, node.GetLocation().GetLineSpan().StartLinePosition.Line + 1, rule, MemberOf(node), Regex.Replace(excerpt, @"\s+", " "));
        var symmetryAllowed = GeometryLayer.SymmetryCallers.Any(prefix => file.StartsWith(prefix, StringComparison.Ordinal));

        foreach (var access in root.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
        {
            var target = access.Expression.ToString();
            var name = access.Name.Identifier.Text;
            if (target is "Math" or "MathF" or "double" or "float" && (TrigNames.Contains(name) || name == "PI"))
                yield return At(access, GeometryLayer.Trigonometry, access.ToString());
            if (!symmetryAllowed && (target == "Symmetry" || target.EndsWith(".Symmetry", StringComparison.Ordinal)) && SymmetryMembers.Contains(name))
                yield return At(access, GeometryLayer.Symmetry, access.ToString());
        }

        foreach (var call in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var callee = call.Expression.ToString();
            if (callee is not ("Math.Ceiling" or "Math.Floor" or "Math.Round") || call.ArgumentList.Arguments.Count == 0) continue;
            if (Regex.IsMatch(call.ArgumentList.Arguments[0].ToString(), @"[-+] ?0\.5\s*$"))
                yield return At(call, GeometryLayer.CellCentre, call.ToString());
        }

        foreach (var loop in root.DescendantNodes().OfType<WhileStatementSyntax>())
            if (Regex.IsMatch(loop.Condition.ToString(), @"^(\w+)\[(\w+)\] ?!= ?\2$"))
                yield return At(loop, GeometryLayer.Grouping, loop.Condition.ToString());

        foreach (var loop in root.DescendantNodes().OfType<ForStatementSyntax>())
            if (loop.Declaration?.Variables is [var variable] && Regex.IsMatch(variable.Identifier.Text, @"^d[xzyuv]$|^(dx|dz)$", RegexOptions.IgnoreCase)
                && variable.Initializer?.Value is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression })
                yield return At(loop, GeometryLayer.Neighbourhood, $"for {variable}");

        foreach (var binary in root.DescendantNodes().OfType<BinaryExpressionSyntax>())
        {
            if (Arithmetic.Contains(binary.Kind()) && (Coordinate.IsMatch(binary.Left.ToString().Trim()) || Coordinate.IsMatch(binary.Right.ToString().Trim())))
                yield return At(binary, GeometryLayer.Coordinate, binary.ToString());
            if (binary.IsKind(SyntaxKind.AddExpression) && Squared(binary.Left) && Squared(binary.Right))
                yield return At(binary, GeometryLayer.Distance, binary.ToString());
            if (binary.IsKind(SyntaxKind.LogicalAndExpression) || binary.IsKind(SyntaxKind.LogicalOrExpression))
            {
                if (binary.Parent is BinaryExpressionSyntax parent && parent.Kind() == binary.Kind()) continue;
                var comparisons = binary.DescendantNodesAndSelf().OfType<BinaryExpressionSyntax>().Count(node =>
                    node.Kind() is SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression
                        or SyntaxKind.GreaterThanExpression or SyntaxKind.GreaterThanOrEqualExpression);
                if (comparisons >= 4 && AxisWord.IsMatch(binary.ToString()))
                    yield return At(binary, GeometryLayer.Inside, binary.ToString());
            }
            if (binary.IsKind(SyntaxKind.SubtractExpression) && Axis.IsMatch(binary.Right.ToString())
                && Regex.IsMatch(binary.Left.ToString(), @"^2 ?\* ?|- ?1$"))
                yield return At(binary, GeometryLayer.Turn, binary.ToString());
        }

        foreach (var pair in root.DescendantNodes().Where(node => node is TupleExpressionSyntax or ArgumentListSyntax))
        {
            var parts = pair is TupleExpressionSyntax tuple ? tuple.Arguments.Select(argument => argument.Expression).ToList()
                : ((ArgumentListSyntax)pair).Arguments.Select(argument => argument.Expression).ToList();
            if (parts.Count != 2) continue;
            var negated = parts.OfType<PrefixUnaryExpressionSyntax>()
                .Count(part => part.IsKind(SyntaxKind.UnaryMinusExpression) && Axis.IsMatch(part.Operand.ToString()));
            var plain = parts.Count(part => Axis.IsMatch(part.ToString()));
            var bare = parts.Select(part => part.ToString().TrimStart('-').Trim()).ToList();
            if (negated == 1 && plain == 1 && bare[0] != bare[1] && SwapsAxes(bare[0], bare[1]))
                yield return At(pair, GeometryLayer.Turn, pair.ToString());
        }

        foreach (var method in root.DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            if (method.ParameterList.Parameters.Count == 0 || ObjectMembers.Contains(method.Identifier.Text)) continue;
            if (method.Modifiers.Any(SyntaxKind.OverrideKeyword)) continue;
            var key = Signature(method);
            if (!NamesGeom(key, geomTypes) || !signatures.TryGetValue(key, out var same)) continue;
            var called = method.DescendantNodes().OfType<InvocationExpressionSyntax>()
                .Select(call => call.Expression switch { MemberAccessExpressionSyntax access => access.Name.Identifier.Text, var other => other.ToString() }).ToHashSet();
            if (same.Any(geom => called.Contains(geom[(geom.LastIndexOf('.') + 1)..]))) continue;
            yield return At(method, GeometryLayer.Lookalike, $"{method.Identifier.Text}({key}) has the signature of {string.Join(", ", same.Take(3))}");
        }
    }

    static bool Squared(ExpressionSyntax expression) =>
        expression is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.MultiplyExpression } product && product.Left.ToString() == product.Right.ToString();

    // A quarter turn swaps the axes: (-dz, dx) or (z, -x), never (-x, x2).
    static bool SwapsAxes(string first, string second)
    {
        static char? AxisLetter(string part) => Regex.Match(part, @"([xzXZ])\w*$") is { Success: true } match ? char.ToLowerInvariant(match.Groups[1].Value[0]) : null;
        return AxisLetter(first) is { } a && AxisLetter(second) is { } b && a != b;
    }

    static IEnumerable<Hit> Script(string file, string[] lines)
    {
        string? function = null;
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var declared = Regex.Match(line, @"(?:function\s+(\w+)|^\s*(?:export\s+)?(?:const|let)\s+(\w+)\s*=\s*(?:\([^)]*\)|\w+)\s*=>|^\s{2,4}(\w+)\s*\([^)]*\)\s*\{)");
            if (declared.Success) function = declared.Groups.Cast<Group>().Skip(1).First(group => group.Success).Value;
            var member = function ?? "-";
            foreach (Match match in Regex.Matches(line, @"Math\.(sin|cos|tan|asin|acos|atan2?|sqrt|hypot|PI)\b"))
                yield return new(file, index + 1, GeometryLayer.Trigonometry, member, match.Value);
            if (Regex.IsMatch(line, @"Math\.(floor|ceil|round)\([^()]*[-+] ?0\.5\)"))
                yield return new(file, index + 1, GeometryLayer.CellCentre, member, line.Trim());
            if (Regex.IsMatch(line, @"\b([\w.]+) ?\* ?\1 ?\+ ?([\w.]+) ?\* ?\2\b"))
                yield return new(file, index + 1, GeometryLayer.Distance, member, line.Trim());
        }
    }
}
