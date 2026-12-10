#:project ../src/PgmStudio.Vocabulary/PgmStudio.Vocabulary.csproj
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
// Run:  dotnet run tools/text-check.cs [--gate] [--summary] [--only rule,rule] [path ...]
//       dotnet run tools/text-check.cs --rules
//       dotnet run tools/text-check.cs --preserved <before> <after>
// A path is a file or a folder, read for *.md. Without --gate it reports and exits 0; with it, any fault exits 1.
// --only holds the run to the named rules (--rules lists them), so a repository can gate a rule at a time.
using System.Text.Json;
using System.Text.RegularExpressions;
using PgmStudio.Vocabulary;

var studioRoot = Path.GetFullPath(Path.Combine(AppContext.GetData("EntryPointFileDirectoryPath") as string
    ?? Directory.GetCurrentDirectory(), ".."));

if (args.Contains("--rules"))
{
    foreach (var rule in Writing.Rules) Console.WriteLine($"{rule.Id,-14} {rule.Says}");
    Console.WriteLine();
    foreach (var surface in TextSurfaces.All)
        Console.WriteLine($"{surface.Name,-20} words {Limit(surface.Words),-4} sentences {Limit(surface.Sentences),-4} "
                          + $"marks [{surface.Forbidden}] checks [{surface.Checks}]");
    return 0;
}

if (args.Contains("--preserved"))
{
    var at = Array.IndexOf(args, "--preserved");
    return Preserved(args[at + 1], args[at + 2]) ? 0 : 1;
}

var gate = args.Contains("--gate");
var onlyAt = Array.IndexOf(args, "--only");
var only = onlyAt >= 0 ? args[onlyAt + 1].Split(',').ToHashSet() : null;
var summaryOnly = args.Contains("--summary");
var paths = args.Where((arg, index) => !arg.StartsWith("--", StringComparison.Ordinal) && (onlyAt < 0 || index != onlyAt + 1)).ToList();
if (paths.Count == 0) paths.Add(Directory.GetCurrentDirectory());

var files = paths.SelectMany(path => Directory.Exists(path)
        ? Directory.EnumerateFiles(path, "*.md", SearchOption.AllDirectories)
            .Where(file => !file.Contains("/node_modules/") && !file.Contains("/bin/") && !file.Contains("/obj/"))
        : [path])
    .Select(Path.GetFullPath).Distinct().Order().ToList();

// The task board may name the map a task came from, so the agent that takes the task can look at the cause.
HashSet<string> boardFiles = ["BACKLOG.md", "TODO.md"];
var mapNames = new Lazy<Func<string, bool>>(LoadMapNames);
var totals = new Dictionary<string, int>();
var faulty = 0;

foreach (var file in files)
{
    var inStudio = file.StartsWith(studioRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    var namesMaps = !inStudio || boardFiles.Contains(Path.GetRelativePath(studioRoot, file));
    var faults = new List<(int Line, WritingFault Fault)>();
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
