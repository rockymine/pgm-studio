using PgmStudio.CodeCheck.Rules;
using PgmStudio.Vocabulary;

namespace PgmStudio.CodeCheck.Tests;

/// <summary>A body held twice is a twin wherever it stands, and a change that copies or moves a body between projects is caught.</summary>
public sealed class TwinsAndMovesTests
{
    private const string Clamp =
        "    public static int Clamp(int value, int low, int high)\n    {\n        if (value < low) return low;\n        if (value > high) return high;\n        return value;\n    }\n";

    private const string ClampRenamed =
        "    public static int Bound(int amount, int floor, int ceiling)\n    {\n        if (amount < floor) return floor;\n        if (amount > ceiling) return ceiling;\n        return amount;\n    }\n";

    private static (string, string) Type(string path, string space, string name, string body) =>
        (path, $"namespace {space};\npublic static class {name}\n{{\n{body}}}\n");

    [Test]
    public async Task One_body_under_two_names_in_two_projects_is_a_twin_and_a_short_body_is_not()
    {
        using var fixture = Fixture.Of(
            Type("src/PgmStudio.Pgm/Write/Numbers.cs", "PgmStudio.Pgm", "Numbers", Clamp + "    public static int One() => 1;\n"),
            Type("src/PgmStudio.Build/Lay/Heights.cs", "PgmStudio.Build", "Heights", ClampRenamed + "    public static int Uno() => 1;\n"));
        var hits = new Twins().Find(fixture.Read()).Hits;

        await Assert.That(hits.Select(hit => hit.Member)).IsEquivalentTo(new[] { "Numbers.Clamp(int,int,int)", "Heights.Bound(int,int,int)" });
    }

    [Test]
    public async Task A_body_added_while_its_twin_stays_in_another_project_is_a_copy()
    {
        using var before = Fixture.Of(Fixture.Project("Pgm"), Type("src/PgmStudio.Pgm/Write/Numbers.cs", "PgmStudio.Pgm", "Numbers", Clamp));
        using var after = Fixture.Of(Fixture.Project("Pgm"), Fixture.Project("Build"),
            Type("src/PgmStudio.Pgm/Write/Numbers.cs", "PgmStudio.Pgm", "Numbers", Clamp),
            Type("src/PgmStudio.Build/Lay/Heights.cs", "PgmStudio.Build", "Heights", ClampRenamed));
        var hits = Moves.Find(before.Read(), after.Read(), []).Hits;

        await Assert.That(hits.Select(hit => (hit.Rule.Id, hit.Member))).IsEquivalentTo(new[] { (CodeShape.Copy.Id, "Heights.Bound(int,int,int)") });
    }

    [Test]
    public async Task A_body_moved_between_projects_fails_until_the_move_is_written_down()
    {
        using var before = Fixture.Of(Fixture.Project("Pgm"), Fixture.Project("Build"),
            Type("src/PgmStudio.Pgm/Write/Numbers.cs", "PgmStudio.Pgm", "Numbers", Clamp + "    public static int One() => 1;\n"));
        using var after = Fixture.Of(Fixture.Project("Pgm"), Fixture.Project("Build"),
            Type("src/PgmStudio.Pgm/Write/Numbers.cs", "PgmStudio.Pgm", "Numbers", "    public static int One() => 1;\n"),
            Type("src/PgmStudio.Build/Lay/Heights.cs", "PgmStudio.Build", "Heights", Clamp));

        var unnamed = Moves.Find(before.Read(), after.Read(), []).Hits;
        await Assert.That(unnamed.Select(hit => (hit.Rule.Id, hit.Member))).IsEquivalentTo(new[] { (CodeShape.Move.Id, "Heights.Clamp(int,int,int)") });

        var named = Moves.Find(before.Read(), after.Read(), [new MoveDecision("Heights.Clamp(int,int,int)", "PgmStudio.Pgm", "PgmStudio.Build", "heights are laid")]);
        await Assert.That(named.Hits).IsEmpty();

        var reasonless = Moves.Find(before.Read(), after.Read(), [new MoveDecision("Heights.Clamp(int,int,int)", "PgmStudio.Pgm", "PgmStudio.Build", " ")]);
        await Assert.That(reasonless.Hits.Select(hit => hit.Rule.Id)).IsEquivalentTo(new[] { CodeShape.Move.Id });
    }

    [Test]
    public async Task A_folder_line_names_every_move_into_the_files_directly_in_that_folder()
    {
        using var before = Fixture.Of(Fixture.Project("Pgm"), Fixture.Project("Build"),
            Type("src/PgmStudio.Pgm/Write/Numbers.cs", "PgmStudio.Pgm", "Numbers", Clamp + "    public static int One() => 1;\n"));
        using var after = Fixture.Of(Fixture.Project("Pgm"), Fixture.Project("Build"),
            Type("src/PgmStudio.Pgm/Write/Numbers.cs", "PgmStudio.Pgm", "Numbers", "    public static int One() => 1;\n"),
            Type("src/PgmStudio.Build/Lay/Heights.cs", "PgmStudio.Build", "Heights", Clamp));

        var folder = Moves.Find(before.Read(), after.Read(), [new MoveDecision("src/PgmStudio.Build/Lay/", "PgmStudio.Pgm", "PgmStudio.Build", "heights are laid")]);
        await Assert.That(folder.Hits).IsEmpty();

        var file = Moves.Find(before.Read(), after.Read(), [new MoveDecision("src/PgmStudio.Build/Lay/Heights.cs", "PgmStudio.Pgm", "PgmStudio.Build", "heights are laid")]);
        await Assert.That(file.Hits).IsEmpty();

        var parent = Moves.Find(before.Read(), after.Read(), [new MoveDecision("src/PgmStudio.Build/", "PgmStudio.Pgm", "PgmStudio.Build", "heights are laid")]);
        await Assert.That(parent.Hits.Select(hit => hit.Rule.Id)).IsEquivalentTo(new[] { CodeShape.Move.Id });
    }

    [Test]
    public async Task A_body_moved_inside_one_project_is_not_a_move()
    {
        using var before = Fixture.Of(Fixture.Project("Build"), Type("src/PgmStudio.Build/Lay/Numbers.cs", "PgmStudio.Build", "Numbers", Clamp));
        using var after = Fixture.Of(Fixture.Project("Build"), Type("src/PgmStudio.Build/Change/Heights.cs", "PgmStudio.Build", "Heights", Clamp));

        await Assert.That(Moves.Find(before.Read(), after.Read(), []).Hits).IsEmpty();
    }

    private static (string, string) Debt(string rule, params int[] counts) =>
        ($"tools/debts/{rule}.tsv", string.Concat(counts.Select((count, index) => $"src/A{index}.cs\tA{index}.M\t{count}\n")));

    private static (string, string) RuleSource(string rule) =>
        ("src/PgmStudio.Vocabulary/Rules.cs", $"public static class Rules {{ public static readonly object One = new(\"{rule}\", \"\"); }}\n");

    [Test]
    public async Task A_debt_list_that_owes_more_after_a_change_fails_and_one_that_owes_less_does_not()
    {
        using var before = Fixture.Of(RuleSource("twins-body"), Debt("twins-body", 2, 1), Debt("homes-folder", 3));
        using var after = Fixture.Of(RuleSource("twins-body"), Debt("twins-body", 2, 1, 1), Debt("homes-folder", 2));
        var hits = Debts.Growth(before.Root, after.Root, new HashSet<string>());

        await Assert.That(hits.Select(hit => (hit.Rule.Id, hit.Member))).IsEquivalentTo(new[] { (CodeShape.DebtGrows.Id, "twins-body") });
    }

    [Test]
    public async Task A_debt_list_new_beside_a_standing_rule_fails_and_one_new_with_its_rule_does_not()
    {
        using var before = Fixture.Of(RuleSource("twins-body"), Debt("homes-folder", 1));
        using var after = Fixture.Of(RuleSource("twins-body"), Debt("homes-folder", 1), Debt("twins-body", 1), Debt("writers-new", 4));
        var hits = Debts.Growth(before.Root, after.Root, new HashSet<string>());

        await Assert.That(hits.Select(hit => hit.Member)).IsEquivalentTo(new[] { "twins-body" });
    }

    [Test]
    public async Task A_reference_to_a_project_new_in_the_change_is_no_growth_and_one_to_a_standing_project_is()
    {
        const string list = "tools/debts/homes-reference.tsv";
        var owed = (list, "src/PgmStudio.Geom/Shapes/A.cs\tPgmStudio.Fields\t2\n");
        using var without = Fixture.Of(RuleSource("homes-reference"), (list, "# none\n"));
        using var with = Fixture.Of(RuleSource("homes-reference"), Fixture.Project("Fields"), (list, "# none\n"));
        using var after = Fixture.Of(RuleSource("homes-reference"), Fixture.Project("Fields"), owed);

        await Assert.That(Debts.Growth(without.Root, after.Root, new HashSet<string>())).IsEmpty();
        await Assert.That(Debts.Growth(with.Root, after.Root, new HashSet<string>()).Select(hit => hit.Member))
            .IsEquivalentTo(new[] { "homes-reference", "PgmStudio.Geom -> PgmStudio.Fields" });
    }

    [Test]
    public async Task A_reference_pair_that_owes_more_fails_unless_the_rise_sits_in_a_carried_file()
    {
        const string list = "tools/debts/homes-reference.tsv";
        using var before = Fixture.Of(RuleSource("homes-reference"),
            (list, "src/PgmStudio.Pgm/Write/A.cs\tPgmStudio.Domain\t2\nsrc/PgmStudio.Build/Lay/B.cs\tPgmStudio.Domain\t1\n"));
        using var after = Fixture.Of(RuleSource("homes-reference"),
            (list, "src/PgmStudio.Pgm/Write/A.cs\tPgmStudio.Domain\t1\nsrc/PgmStudio.Build/Lay/B.cs\tPgmStudio.Domain\t1\nsrc/PgmStudio.Build/Lay/C.cs\tPgmStudio.Domain\t1\n"));

        var blind = Debts.Growth(before.Root, after.Root, new HashSet<string>());
        await Assert.That(blind.Select(hit => hit.Member)).IsEquivalentTo(new[] { "PgmStudio.Build -> PgmStudio.Domain" });

        var carried = Debts.Growth(before.Root, after.Root, new HashSet<string> { "src/PgmStudio.Build/Lay/C.cs" });
        await Assert.That(carried).IsEmpty();
    }

    [Test]
    public async Task A_kernel_debt_column_that_owes_more_after_a_change_fails()
    {
        using var before = Fixture.Of(Debt("twins-body", 1), ("tools/geom-api.tsv", "Span\tA1\tA run.\tgeom-word\nCut\tO1\tA cut.\t\n"));
        using var after = Fixture.Of(Debt("twins-body", 1), ("tools/geom-api.tsv", "Span\tA1\tA run.\tgeom-word\nCut\tO1\tA cut.\tgeom-word,geom-twin\n"));
        var hits = Debts.Growth(before.Root, after.Root, new HashSet<string>());

        await Assert.That(hits.Select(hit => (hit.File, hit.Member))).IsEquivalentTo(new[] { ("tools/geom-api.tsv", "geom-twin"), ("tools/geom-api.tsv", "geom-word") });
    }
}
