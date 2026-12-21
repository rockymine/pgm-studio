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
    }

    [Test]
    public async Task A_body_moved_inside_one_project_is_not_a_move()
    {
        using var before = Fixture.Of(Fixture.Project("Build"), Type("src/PgmStudio.Build/Lay/Numbers.cs", "PgmStudio.Build", "Numbers", Clamp));
        using var after = Fixture.Of(Fixture.Project("Build"), Type("src/PgmStudio.Build/Change/Heights.cs", "PgmStudio.Build", "Heights", Clamp));

        await Assert.That(Moves.Find(before.Read(), after.Read(), []).Hits).IsEmpty();
    }
}
