using System.Diagnostics;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using PgmStudio.CodeCheck.Index;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Rules;

/// <summary>One member or type a project holds, with the shape of its body.</summary>
public sealed record Held(string Project, string File, int Line, string Key, string Shape);

/// <summary>One move written down in tools/moves.tsv: what moved, from which project, to which, and why.</summary>
public sealed record MoveDecision(string Key, string From, string To, string Reason);

/// <summary>Compares a change with the code it started from: a body added beside its twin, or moved between projects unnamed.</summary>
public static class Moves
{
    /// <summary>The file every move between projects is written down in, relative to the root.</summary>
    public const string DecisionsPath = "tools/moves.tsv";

    /// <summary>Every copy of a body that stays in another project, and every move not written down.</summary>
    public static Run Find(Repository before, Repository after, IReadOnlyList<MoveDecision> decisions)
    {
        var was = HeldBy(before).ToList();
        var now = HeldBy(after).ToList();
        var wasKeys = was.Select(held => (held.Project, held.Key)).ToHashSet();
        var nowShapes = now.GroupBy(held => held.Shape).ToDictionary(group => group.Key, group => group.Select(held => held.Project).ToHashSet());
        var wasShapes = was.GroupBy(held => held.Shape).ToDictionary(group => group.Key, group => group.ToList());
        var hits = new List<Hit>();
        foreach (var added in now.Where(held => !wasKeys.Contains((held.Project, held.Key))))
        {
            if (!wasShapes.TryGetValue(added.Shape, out var sources)) continue;
            foreach (var source in sources.Where(source => source.Project != added.Project).DistinctBy(source => source.Project))
            {
                if (nowShapes[added.Shape].Contains(source.Project))
                    hits.Add(new Hit(CodeShape.Copy, added.File, added.Line, added.Key,
                        $"copies {source.Key}, which still stands in {source.Project} ({source.File})"));
                else if (!decisions.Any(decision => decision.Key == added.Key && decision.From == source.Project && decision.To == added.Project
                                                         && decision.Reason.Trim().Length > 0))
                    hits.Add(new Hit(CodeShape.Move, added.File, added.Line, added.Key,
                        $"moves {source.Key} from {source.Project}; name it in {DecisionsPath} as {added.Key}\t{source.Project}\t{added.Project}\t<why>"));
            }
        }
        return new Run(hits, now.Select(held => held.File).Distinct().Count(), []);
    }

    /// <summary>The decisions written in tools/moves.tsv, none where the file is missing.</summary>
    public static IReadOnlyList<MoveDecision> Decisions(string root)
    {
        var path = Path.Combine(root, DecisionsPath);
        if (!File.Exists(path)) return [];
        return [.. File.ReadAllLines(path).Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split('\t'))
            .Select(parts => new MoveDecision(parts[0], parts[1], parts[2], parts.Length > 3 ? parts[3] : ""))];
    }

    /// <summary>Every member body and every type of the studio's projects, at least as long as a twin is counted at.</summary>
    public static IEnumerable<Held> HeldBy(Repository repository)
    {
        foreach (var file in Twins.Files(repository))
        {
            var project = repository.ProjectOf(file)?.Name ?? "-";
            foreach (var body in Code.Bodies(repository, file).Where(body => body.Tokens >= Code.BodyTokens))
                yield return new Held(project, file, body.Line, body.Key, body.Shape);
            foreach (var type in repository.Syntax(file).DescendantNodes().OfType<BaseTypeDeclarationSyntax>()
                         .Where(type => type.Parent is not BaseTypeDeclarationSyntax))
            {
                var tokens = type.DescendantTokens().Select(token => token.Text).ToList();
                if (tokens.Count >= Code.BodyTokens)
                    yield return new Held(project, file, Code.LineOf(type), Code.TypeName(type), string.Join(' ', tokens));
            }
        }
    }

    /// <summary>The repository as it stood at the merge base with a reference, unpacked into a scratch folder.</summary>
    public static Repository AtMergeBase(string root, string reference)
    {
        var mergeBase = Git(root, "merge-base", reference, "HEAD").Trim();
        var folder = Path.Combine(Path.GetTempPath(), $"codecheck-{mergeBase[..12]}");
        if (!Directory.Exists(folder))
        {
            var scratch = folder + ".part";
            if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
            Directory.CreateDirectory(scratch);
            var archive = Path.Combine(scratch, "base.tar");
            Git(root, "archive", "--output", archive, mergeBase, "--", "src", "tools", "PgmStudio.slnx");
            Run(scratch, "tar", "-xf", archive);
            File.Delete(archive);
            Directory.Move(scratch, folder);
        }
        return Repository.Open(folder);
    }

    private static string Git(string root, params string[] arguments) => Run(root, "git", arguments);

    private static string Run(string folder, string command, params string[] arguments)
    {
        var start = new ProcessStartInfo(command) { RedirectStandardOutput = true, UseShellExecute = false, WorkingDirectory = folder };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new InvalidOperationException($"{command} {string.Join(' ', arguments)} failed");
        return output;
    }
}
