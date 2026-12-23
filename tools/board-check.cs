#:project ../src/PgmStudio.Vocabulary/PgmStudio.Vocabulary.csproj
// Reads the task board: BACKLOG.md, the idea pools under docs/*/ideas.md, and the commit messages as the record of
// shipped and withdrawn ids. An entry runs from its bullet to the next bullet or heading at any indent, and is held to the
// board-entry budget in PgmStudio.Vocabulary.TextSurfaces.
//
// Run:  dotnet run tools/board-check.cs [--gate] [--against <ref>]     counts, entry lengths, and id faults
//       dotnet run tools/board-check.cs --has <id>   where the id is open, and the commits naming it
//       dotnet run tools/board-check.cs --next <prefix>   the next number no board, document or commit message has used
//       dotnet run tools/board-check.cs --dangling   ids docs/ cites in backticks that resolve to nothing
// --gate exits 1 when an id is open twice or a board file holds a [x]. --against also names an id this branch files that
// <ref> has given to another task since the two parted. Every other read is of the branch checked out, so an id filed on
// an unmerged branch is not seen. --has, --next and --dangling need the whole history and refuse a shallow clone.
using System.Text.RegularExpressions;
using PgmStudio.Vocabulary;

var root = Path.GetFullPath(Path.Combine(AppContext.GetData("EntryPointFileDirectoryPath") as string
    ?? Directory.GetCurrentDirectory(), ".."));
string Read(string relative) => File.Exists(Path.Combine(root, relative)) ? File.ReadAllText(Path.Combine(root, relative)) : "";

var boards = new[] { "BACKLOG.md" };
var pools = Directory.EnumerateFiles(Path.Combine(root, "docs"), "ideas.md", SearchOption.AllDirectories)
    .Select(path => Path.GetRelativePath(root, path)).Order().ToList();

var entryStart = new Regex(@"^[ \t]*- (?:\[([ ~x])\] )?\*\*([A-Z]+\d+[a-z]?(?:-[A-Z][\w.]*)?)(?:–([A-Z]+\d+))?", RegexOptions.Multiline);
var entryEnd = new Regex(@"^[ \t]*(?:- (?:\[[ ~x]\] )?\*\*[A-Z]+\d|#{2,} )", RegexOptions.Multiline);
var idToken = new Regex(@"\b([A-Z]{1,3}\d{1,4}[a-z]?)\b");

// Every open entry: the file, the id, its state, and its words.
var entries = new List<(string File, string Id, string State, int Words, int Line)>();
foreach (var file in boards.Concat(pools))
{
    var text = Read(file);
    foreach (Match start in entryStart.Matches(text))
    {
        if (!boards.Contains(file) && start.Groups[1].Success) continue;
        var rest = text[(start.Index + start.Length)..];
        var next = entryEnd.Match(rest);
        var body = text.Substring(start.Index, start.Length + (next.Success ? next.Index : rest.Length));
        var line = text[..start.Index].Count(character => character == '\n') + 1;
        foreach (var id in Expand(start.Groups[2].Value, start.Groups[3].Value))
            entries.Add((file, id, start.Groups[1].Success ? start.Groups[1].Value : "idea", Writing.WordCount(body), line));
    }
}

if (args.Contains("--has"))
{
    var wanted = args[Array.IndexOf(args, "--has") + 1];
    foreach (var entry in entries.Where(entry => entry.Id == wanted)) Console.WriteLine($"{entry.File}:{entry.Line}  open ({entry.State})");
    var shipped = Commits("%h %s%n%b").Split('\0')
        .Where(message => Regex.IsMatch(message, $@"\b{Regex.Escape(wanted)}\b"))
        .Select(message => message.TrimStart().Split('\n')[0]).ToList();
    foreach (var subject in shipped.Take(5)) Console.WriteLine($"commit {subject}");
    if (shipped.Count > 5) Console.WriteLine($"and {shipped.Count - 5} more commits");
    return entries.Any(entry => entry.Id == wanted) || shipped.Count > 0 ? 0 : 1;
}

if (args.Contains("--next"))
{
    var prefix = args[Array.IndexOf(args, "--next") + 1];
    var everywhere = string.Join('\n', boards.Concat(pools).Select(Read))
                     + string.Join('\n', Directory.EnumerateFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories).Select(File.ReadAllText));
    everywhere += Commits("%B");
    var highest = Regex.Matches(everywhere, $@"\b{Regex.Escape(prefix)}(\d+)\b").Select(match => int.Parse(match.Groups[1].Value)).DefaultIfEmpty(0).Max();
    Console.WriteLine($"{prefix}{highest + 1}");
    return 0;
}

var known = entries.Select(entry => entry.Id).ToHashSet();
foreach (var pool in pools) known.UnionWith(idToken.Matches(Read(pool)).Select(match => match.Groups[1].Value));

if (args.Contains("--dangling"))
{
    known.UnionWith(idToken.Matches(Commits("%B")).Select(match => match.Groups[1].Value));
    foreach (var path in Directory.EnumerateFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories).Order())
    {
        var lines = File.ReadAllLines(path);
        for (var index = 0; index < lines.Length; index++)
            foreach (Match cited in Regex.Matches(lines[index], @"`([A-Z]{1,2}\d{1,3}[a-z]?)`"))
                if (!known.Contains(cited.Groups[1].Value))
                    Console.WriteLine($"{Path.GetRelativePath(root, path)}:{index + 1}  {cited.Groups[1].Value}");
    }
    return 0;
}

var open = entries.Where(entry => entry.State != "idea").ToList();
var budget = TextSurfaces.BoardEntry.Words;
var lengths = open.Select(entry => entry.Words).Order().ToList();
foreach (var file in boards) Console.WriteLine($"{file}: {open.Count(entry => entry.File == file)} entries");
foreach (var pool in pools) Console.WriteLine($"{pool}: {entries.Count(entry => entry.File == pool)} ideas");
if (lengths.Count > 0)
    Console.WriteLine($"open entries: {lengths.Count}, {lengths.Sum()} words, median {lengths[lengths.Count / 2]}, "
                      + $"over {budget}: {lengths.Count(words => words > budget)}");
Console.WriteLine("prefixes: " + string.Join(", ", open.GroupBy(entry => Regex.Match(entry.Id, "^[A-Z]+").Value)
    .OrderByDescending(group => group.Count()).Select(group => $"{group.Key} {group.Count()}")));
foreach (var entry in open.Where(entry => entry.Words > budget).OrderByDescending(entry => entry.Words))
    Console.WriteLine($"  over budget  {entry.File}:{entry.Line}  {entry.Id}  {entry.Words} words");

var faults = new List<string>();
foreach (var group in entries.GroupBy(entry => entry.Id).Where(group => group.Count() > 1))
    faults.Add($"{group.Key} is open {group.Count()} times: " + string.Join(", ", group.Select(entry => $"{entry.File}:{entry.Line}")));
foreach (var entry in open.Where(entry => entry.State == "x")) faults.Add($"{entry.File}:{entry.Line}  {entry.Id} is done and still on the board");
if (args.Contains("--against"))
{
    var other = args[Array.IndexOf(args, "--against") + 1];
    var parted = Git("merge-base", "HEAD", other).Trim();
    if (parted.Length == 0)
    {
        Console.Error.WriteLine($"this branch and {other} share no commit: fetch {other} with its history");
        return 2;
    }
    foreach (var file in boards)
    {
        var (before, theirs) = (Titles(Git("show", $"{parted}:{file}")), Titles(Git("show", $"{other}:{file}")));
        foreach (var (id, title) in Titles(Read(file)))
            if (!before.ContainsKey(id) && theirs.TryGetValue(id, out var taken) && taken != title)
                faults.Add($"{id} is filed here and on {other} for another task, take the next free id: {taken}");
    }
}
foreach (var fault in faults) Console.WriteLine($"  fault  {fault}");
Console.WriteLine(faults.Count == 0 ? "ids: every open id is in one place" : $"ids: {faults.Count} fault(s)");
return args.Contains("--gate") && faults.Count > 0 ? 1 : 0;

// The heading line of each open entry of a board, by its id.
Dictionary<string, string> Titles(string text) => text.Split('\n').Select(line => (Start: entryStart.Match(line), Line: line.Trim()))
    .Where(entry => entry.Start.Success).GroupBy(entry => entry.Start.Groups[2].Value).ToDictionary(group => group.Key, group => group.First().Line);

// Every commit message on the branch in the given git format, NUL between commits: the record of an id off the board.
string Commits(string format)
{
    if (Git("rev-parse", "--is-shallow-repository").Trim() != "false")
    {
        Console.Error.WriteLine("this clone lacks the history that names used ids: run git fetch --unshallow --filter=tree:0 origin");
        Environment.Exit(2);
    }
    return Git("log", "-z", $"--format={format}");
}

string Git(params string[] arguments)
{
    using var git = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git", arguments)
        { WorkingDirectory = root, RedirectStandardOutput = true })!;
    var output = git.StandardOutput.ReadToEnd();
    git.WaitForExit();
    return output;
}

// An entry heading a range of ids, G107–G111, stands for each of them.
static IEnumerable<string> Expand(string first, string last)
{
    if (last.Length == 0) { yield return first; yield break; }
    var prefix = Regex.Match(first, "^[A-Z]+").Value;
    var from = int.Parse(Regex.Match(first, @"\d+").Value);
    var to = int.Parse(Regex.Match(last, @"\d+").Value);
    for (var number = from; number <= to && to - from < 50; number++) yield return $"{prefix}{number}";
}
