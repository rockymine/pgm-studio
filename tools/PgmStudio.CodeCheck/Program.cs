using PgmStudio.CodeCheck.Index;
using PgmStudio.CodeCheck.Rules;
using PgmStudio.CodeCheck.Tracing;
using PgmStudio.Vocabulary;

return PgmStudio.CodeCheck.Cli.Run(args, Console.Out);

namespace PgmStudio.CodeCheck
{
    /// <summary>The checker's command line: three verbs over one index, plus the lists of rules and readings, the debt writer and the word bag.</summary>
    public static class Cli
    {
        /// <summary>The families a gate runs with no family named: every one that needs no change to compare against.</summary>
        public static readonly IReadOnlyList<string> GatedByDefault = ["geometry", "kernel", "homes", "writers", "readings", "twins", "words"];

        private const string Usage = """
            codecheck rules
            codecheck readings                      every reading of Measures with the question it answers
            codecheck check|gate writing [--summary] [--only rule,rule] [--code] [--changed <ref>] [path ...]
            codecheck check|gate geometry|kernel|homes|writers|readings|twins|words
            codecheck check|gate moves --changed <ref>
            codecheck gate                          every family but writing and moves
            codecheck debts geometry|homes|writers|readings|twins|words|kernel [--take-debts]
            codecheck trace <name> [argument] [--in <folder>]    codecheck trace lists the traces
            codecheck preserved <before> <after>
            --root <folder> reads another repository; the default is the one holding PgmStudio.slnx above the working folder or the checker.
            """;

        /// <summary>Runs one command and answers its exit code: 1 where a gate fails or the command is wrong.</summary>
        public static int Run(string[] args, TextWriter output)
        {
            var rootAt = Array.IndexOf(args, "--root");
            var root = rootAt >= 0 ? Path.GetFullPath(args[rootAt + 1]) : DefaultRoot();
            if (rootAt >= 0) args = [.. args.Where((_, index) => index != rootAt && index != rootAt + 1)];
            if (args.Length == 0)
            {
                output.WriteLine(Usage);
                return 1;
            }
            var verb = args[0];
            var rest = args[1..];
            var family = rest.FirstOrDefault(arg => !arg.StartsWith("--", StringComparison.Ordinal));

            switch (verb)
            {
                case "rules":
                    foreach (var rule in Writing.Rules.Concat(GeometryLayer.Rules).Concat(GeometryLayer.KernelRules).Concat(CodeShape.Rules))
                        output.WriteLine($"{rule.Id,-18} {rule.Says}");
                    output.WriteLine();
                    foreach (var surface in TextSurfaces.All)
                        output.WriteLine($"{surface.Name,-20} words {WritingCheck.Limit(surface.Words),-4} sentences {WritingCheck.Limit(surface.Sentences),-4} "
                                         + $"marks [{surface.Forbidden}] checks [{surface.Checks}]");
                    return 0;
                case "readings":
                    foreach (var line in Readings.Listed(Repository.Open(root))) output.WriteLine(line);
                    return 0;
                case "preserved" when rest.Length == 2:
                    return WritingCheck.Preserved(rest[0], rest[1], output) ? 0 : 1;
                case "trace":
                    return Trace(Repository.Open(root), rest, output);
                case "check" or "gate":
                {
                    var gate = verb == "gate";
                    if (family is null && gate)
                    {
                        var repository = Repository.Open(root);
                        var failed = false;
                        foreach (var name in GatedByDefault)
                        {
                            output.WriteLine($"== {name}");
                            failed |= Check(repository, name, [], output);
                            output.WriteLine();
                        }
                        return failed ? 1 : 0;
                    }
                    if (family is null) break;
                    var options = rest.Where(arg => arg != family).ToArray();
                    if (family == "writing")
                        return WritingCheck.Run(root, options, output) && gate ? 1 : 0;
                    return Check(Repository.Open(root), family, options, output) && gate ? 1 : 0;
                }
                case "debts" when family is not null:
                    return Write(Repository.Open(root), family, rest.Contains("--take-debts"), output);
            }
            output.WriteLine(Usage);
            return 1;
        }

        /// <summary>The families that count hits against debt lists, by name.</summary>
        public static IDebtFamily? Family(string name) => name switch
        {
            "geometry" => new Geometry(),
            "homes" => new Homes(),
            "writers" => new Writers(),
            "readings" => new Readings(),
            "twins" => new Twins(),
            "words" => new Spelling(),
            _ => null,
        };

        private static bool Check(Repository repository, string name, string[] options, TextWriter output)
        {
            if (name == "kernel") return Kernel.Run(repository, false, false, output);
            if (name == "moves")
            {
                var changedAt = Array.IndexOf(options, "--changed");
                if (changedAt < 0) throw new ArgumentException("moves compares a change: give --changed <ref>");
                var before = Moves.AtMergeBase(repository.Root, options[changedAt + 1]);
                var decisions = Moves.Decisions(repository.Root);
                var moved = Moves.Find(before, repository, decisions);
                var carried = Moves.Carried(repository, decisions, Moves.Decisions(before.Root));
                var run = moved with { Hits = [.. moved.Hits, .. Debts.Growth(before.Root, repository.Root, carried)] };
                return Debts.Report(new MovesFamily(), run, repository.Root, false, output);
            }
            var family = Family(name) ?? throw new ArgumentException($"no family named {name}");
            return Debts.Report(family, family.Find(repository), repository.Root, true, output);
        }

        private static int Write(Repository repository, string name, bool takeDebts, TextWriter output)
        {
            if (name == "kernel")
            {
                Kernel.Run(repository, true, takeDebts, output);
                return 0;
            }
            var family = Family(name);
            if (family is null)
            {
                output.WriteLine($"no family named {name} keeps debt lists");
                return 1;
            }
            var run = family.Find(repository);
            foreach (var rule in family.Rules)
                Debts.Write(repository.Root, rule, run.Hits.Where(hit => hit.Rule == rule), family);
            output.WriteLine($"{run.Hits.Count} hit(s) under {family.Rules.Count} rule(s) written to {Debts.Folder}");
            return 0;
        }

        private static int Trace(Repository repository, string[] rest, TextWriter output)
        {
            if (rest.Length == 0)
            {
                foreach (var (name, answers, _) in Traces.All) output.WriteLine($"{name,-12} {answers}");
                return 0;
            }
            var inAt = Array.IndexOf(rest, "--in");
            var folder = inAt >= 0 ? rest[inAt + 1] : "src";
            var argument = rest.Skip(1).Where((arg, index) => index + 1 != inAt && index + 1 != inAt + 1).FirstOrDefault() ?? "";
            return Traces.Print(repository, rest[0], argument, folder, output) ? 0 : 1;
        }

        private static string DefaultRoot()
        {
            try
            {
                return Repository.FindRoot(Directory.GetCurrentDirectory());
            }
            catch (DirectoryNotFoundException)
            {
                return Repository.FindRoot(AppContext.BaseDirectory);
            }
        }

        private sealed class MovesFamily : IDebtFamily
        {
            public string Name => "moves";

            public IReadOnlyList<CheckRule> Rules { get; } = [CodeShape.Copy, CodeShape.Move, CodeShape.DebtGrows];

            public IReadOnlySet<string> Gated { get; } = new HashSet<string> { CodeShape.Copy.Id, CodeShape.Move.Id, CodeShape.DebtGrows.Id };

            public Run Find(Repository repository) => throw new NotSupportedException("moves compares two repositories");
        }
    }
}
