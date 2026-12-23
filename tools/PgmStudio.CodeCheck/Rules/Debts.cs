using PgmStudio.CodeCheck.Index;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Rules;

/// <summary>One place the code breaks a rule, with its file, line, member and words.</summary>
public sealed record Hit(CheckRule Rule, string File, int Line, string Member, string Excerpt)
{
    /// <summary>The key a debt list counts a hit under: its file and member, so lines may move.</summary>
    public string Key => $"{File}\t{Member}";
}

/// <summary>What a run of a family found: its hits, the files read, and failures that are not hits.</summary>
public sealed record Run(IReadOnlyList<Hit> Hits, int FilesRead, IReadOnlyList<string> Failures)
{
    /// <summary>The lines a report prints after the new hits of a rule, by the rule's id: what to use in their place.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Instead { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
}

/// <summary>A family of rules that counts its hits against one debt list per rule under tools/debts.</summary>
public interface IDebtFamily
{
    /// <summary>The family's name on the command line.</summary>
    string Name { get; }

    /// <summary>The family's rules, in report order.</summary>
    IReadOnlyList<CheckRule> Rules { get; }

    /// <summary>The rules a gate fails on; the others only report.</summary>
    IReadOnlySet<string> Gated { get; }

    /// <summary>Whether every line of the family's debt lists names who takes it down.</summary>
    bool Owned => false;

    /// <summary>Reads the repository for every hit of the family's rules.</summary>
    Run Find(Repository repository);
}

/// <summary>One debt list: the hits a rule still owes, counted by file and member, which may only shrink.</summary>
public static class Debts
{
    /// <summary>The folder every debt list sits in, relative to the root.</summary>
    public const string Folder = "tools/debts";

    /// <summary>The path of a rule's debt list, relative to the root.</summary>
    public static string PathOf(CheckRule rule) => $"{Folder}/{rule.Id}.tsv";

    /// <summary>The owner a rewritten list gives a line nobody has taken yet.</summary>
    public const string NoOwner = "?";

    /// <summary>A rule's debt list, empty where it has none.</summary>
    public static Dictionary<string, int> Read(string root, CheckRule rule) =>
        Lines(root, rule).ToDictionary(line => line.Key, line => line.Count, StringComparer.Ordinal);

    /// <summary>The owner each line of a rule's debt list names, <see cref="NoOwner"/> where it names none.</summary>
    public static Dictionary<string, string> Owners(string root, CheckRule rule) =>
        Lines(root, rule).ToDictionary(line => line.Key, line => line.Owner, StringComparer.Ordinal);

    private static IEnumerable<(string Key, int Count, string Owner)> Lines(string root, CheckRule rule)
    {
        var path = Path.Combine(root, PathOf(rule));
        return !File.Exists(path) ? [] : File.ReadAllLines(path).Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split('\t'))
            .Select(parts => ($"{parts[0]}\t{parts[1]}", int.Parse(parts[2]), parts.Length > 3 && parts[3].Trim().Length > 0 ? parts[3] : NoOwner));
    }

    /// <summary>Rewrites a rule's debt list from its hits, keeps the owners it names, and deletes the list where there are no hits.</summary>
    public static void Write(string root, CheckRule rule, IEnumerable<Hit> hits, IDebtFamily family)
    {
        var owners = family.Owned ? Owners(root, rule) : null;
        var path = Path.Combine(root, PathOf(rule));
        var counts = hits.GroupBy(hit => hit.Key).OrderBy(group => group.Key, StringComparer.Ordinal).ToList();
        if (counts.Count == 0)
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, new[]
            {
                $"# {rule.Id}: {rule.Says}",
                $"# file\tmember\tcount{(owners is null ? "" : "\towner")}: the hits this rule still owes; written by codecheck debts {family.Name}, and a line may only fall",
            }
            .Concat(counts.Select(group => $"{group.Key}\t{group.Count()}{(owners is null ? "" : $"\t{owners.GetValueOrDefault(group.Key, NoOwner)}")}")));
    }

    /// <summary>Prints a family's run against its debt lists, and answers whether a gate fails.</summary>
    public static bool Report(IDebtFamily family, Run run, string root, bool useDebts, TextWriter output)
    {
        var debts = family.Rules.ToDictionary(rule => rule.Id, rule => useDebts ? Read(root, rule) : new Dictionary<string, int>(StringComparer.Ordinal));
        var fresh = run.Hits.GroupBy(hit => (hit.Rule.Id, hit.Key))
            .Where(group => group.Count() > debts[group.Key.Id].GetValueOrDefault(group.Key.Key)).ToList();
        foreach (var group in fresh)
        {
            var allowed = debts[group.Key.Id].GetValueOrDefault(group.Key.Key);
            var first = group.First();
            output.WriteLine($"{first.File}: {group.Count()} {first.Rule.Id} in {first.Member}"
                             + (allowed > 0 ? $", {allowed} allowed by the debt list" : ""));
            foreach (var hit in group) output.WriteLine($"  {hit.Line,5}  {hit.Rule.Id}: {hit.Excerpt}");
        }
        foreach (var rule in fresh.Select(group => group.Key.Id).Distinct())
            foreach (var line in run.Instead.GetValueOrDefault(rule, [])) output.WriteLine(line);
        var unowned = !useDebts || !family.Owned ? []
            : family.Rules.SelectMany(rule => Owners(root, rule).Where(line => line.Value == NoOwner).Select(line => (Rule: rule.Id, line.Key))).ToList();
        foreach (var (rule, key) in unowned)
            output.WriteLine($"{Folder}/{rule}.tsv: {key.Replace('\t', ' ')} names no owner; write who takes it down in the last column");
        var counts = run.Hits.GroupBy(hit => (hit.Rule.Id, hit.Key)).ToDictionary(group => group.Key, group => group.Count());
        var stale = debts.SelectMany(pair => pair.Value.Select(debt => (Rule: pair.Key, debt.Key, Allowed: debt.Value)))
            .Where(debt => counts.GetValueOrDefault((debt.Rule, debt.Key)) < debt.Allowed).ToList();
        foreach (var (rule, key, allowed) in stale)
            output.WriteLine($"{Folder}/{rule}.tsv: {key.Replace('\t', ' ')} allows {allowed} and the code has {counts.GetValueOrDefault((rule, key))}; lower the line");
        foreach (var failure in run.Failures) output.WriteLine(failure);

        var byRule = run.Hits.GroupBy(hit => hit.Rule.Id).OrderByDescending(group => group.Count()).Select(group => $"{group.Key} {group.Count()}");
        output.WriteLine();
        output.WriteLine($"{run.FilesRead} file(s), {run.Hits.Count} hit(s): {string.Join(", ", byRule)}");
        if (useDebts)
            output.WriteLine($"{fresh.Sum(group => group.Count() - debts[group.Key.Id].GetValueOrDefault(group.Key.Key))} new against the debt lists, "
                             + $"{stale.Count} debt line(s) to lower");
        return fresh.Any(group => family.Gated.Contains(group.Key.Id))
               || stale.Any(debt => family.Gated.Contains(debt.Rule))
               || unowned.Count > 0
               || run.Failures.Count > 0;
    }

    /// <summary>Every debt total a change raised, references to a project new in the change aside; raised reference pairs; new lists of standing rules.</summary>
    public static IReadOnlyList<Hit> Growth(string before, string after, IReadOnlySet<string> carried)
    {
        if (!Directory.Exists(Path.Combine(before, Folder))) return [];
        var vocabulary = Path.Combine(before, "src/PgmStudio.Vocabulary");
        var rulesBefore = !Directory.Exists(vocabulary) ? ""
            : string.Concat(Directory.EnumerateFiles(vocabulary, "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
        var hits = new List<Hit>();
        foreach (var path in Directory.EnumerateFiles(Path.Combine(after, Folder), "*.tsv").Order(StringComparer.Ordinal))
        {
            var id = Path.GetFileNameWithoutExtension(path);
            var file = $"{Folder}/{id}.tsv";
            var rule = new CheckRule(id, "");
            var owed = Read(after, rule);
            if (id == CodeShape.HomeReference.Id)
                owed = owed.Where(debt => !IsNewProject(before, after, debt.Key.Split('\t')[^1])).ToDictionary(StringComparer.Ordinal);
            var now = owed.Values.Sum();
            var old = Path.Combine(before, file);
            if (File.Exists(old))
            {
                var was = Read(before, rule).Values.Sum();
                if (now > was) hits.Add(new Hit(CodeShape.DebtGrows, file, 1, id, $"owes {now}, owed {was} before the change"));
                if (id == CodeShape.HomeReference.Id) hits.AddRange(PairGrowth(Read(before, rule), owed, carried, file));
            }
            else if (rulesBefore.Contains($"\"{id}\"", StringComparison.Ordinal))
                hits.Add(new Hit(CodeShape.DebtGrows, file, 1, id, $"owes {now}, and the rule stood before the change with no debts"));
        }
        var manifest = "tools/geom-api.tsv";
        var kernelBefore = KernelDebts(Path.Combine(before, manifest));
        foreach (var (rule, now) in KernelDebts(Path.Combine(after, manifest)).OrderBy(pair => pair.Key, StringComparer.Ordinal))
            if (now > kernelBefore.GetValueOrDefault(rule))
                hits.Add(new Hit(CodeShape.DebtGrows, manifest, 1, rule, $"owes {now}, owed {kernelBefore.GetValueOrDefault(rule)} before the change"));
        return hits;
    }

    private static bool IsNewProject(string before, string after, string project)
    {
        var file = $"src/{project}/{project}.csproj";
        return File.Exists(Path.Combine(after, file)) && !File.Exists(Path.Combine(before, file));
    }

    private static IEnumerable<Hit> PairGrowth(Dictionary<string, int> was, Dictionary<string, int> now, IReadOnlySet<string> carried, string file)
    {
        var before = Pairs(was, _ => true);
        foreach (var (pair, owed) in Pairs(now, path => !carried.Contains(path)).OrderBy(pair => pair.Key, StringComparer.Ordinal))
            if (owed > before.GetValueOrDefault(pair))
                yield return new Hit(CodeShape.DebtGrows, file, 1, pair,
                    $"owes {owed} outside the files a new line in {Moves.DecisionsPath} names, owed {before.GetValueOrDefault(pair)} before the change");
    }

    private static Dictionary<string, int> Pairs(Dictionary<string, int> debts, Func<string, bool> counted) =>
        debts.Select(debt => (Path: debt.Key.Split('\t')[0], Home: debt.Key.Split('\t')[^1], Count: debt.Value))
            .Where(debt => counted(debt.Path))
            .GroupBy(debt => $"{debt.Path.Split('/')[1]} -> {debt.Home}")
            .ToDictionary(group => group.Key, group => group.Sum(debt => debt.Count), StringComparer.Ordinal);

    private static Dictionary<string, int> KernelDebts(string path) =>
        !File.Exists(path) ? [] : File.ReadAllLines(path).Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split('\t')).Where(parts => parts.Length > 3)
            .SelectMany(parts => parts[3].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .GroupBy(rule => rule).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
}
