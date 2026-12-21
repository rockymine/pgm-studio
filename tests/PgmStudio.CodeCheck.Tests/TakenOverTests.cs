namespace PgmStudio.CodeCheck.Tests;

/// <summary>The three checks the checker took over still find what they found: writing faults, geometry outside Geom, and Geom off its manifest.</summary>
public sealed class TakenOverTests
{
    [Test]
    public async Task A_dash_in_a_document_paragraph_is_a_writing_fault_and_the_gate_fails_on_it()
    {
        using var fixture = Fixture.Of(("docs/note.md", "The reader turns the sketch into pieces \u2014 and nothing else does.\n"));
        var (code, output) = fixture.Run("gate", "writing", Path.Combine(fixture.Root, "docs"));

        await Assert.That(output).Contains("mark: '\u2014'");
        await Assert.That(code).IsEqualTo(1);
    }

    [Test]
    public async Task Trigonometry_outside_Geom_is_a_hit_that_the_gate_fails_until_it_is_a_debt()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Lay/Slope.cs", "namespace PgmStudio.Build;\npublic static class Slope { public static double Of(double run) => Math.Atan(run); }\n"),
            ("src/PgmStudio.Geom/Atoms/Angle.cs", "namespace PgmStudio.Geom;\npublic static class Angle { public static double Of(double run) => Math.Atan(run); }\n"));
        var first = fixture.Run("gate", "geometry");
        await Assert.That(first.Code).IsEqualTo(1);
        await Assert.That(first.Output).Contains("src/PgmStudio.Build/Lay/Slope.cs: 1 geom-trig in Slope.Of");
        await Assert.That(first.Output).DoesNotContain("Angle.cs");

        fixture.Run("debts", "geometry");
        await Assert.That(fixture.Run("gate", "geometry").Code).IsEqualTo(0);
    }

    [Test]
    public async Task A_public_member_of_Geom_with_no_manifest_line_fails_the_kernel()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Geom/Atoms/Span.cs", "namespace PgmStudio.Geom;\n/// <summary>A half open run of blocks on one axis.</summary>\npublic readonly record struct Span(int Min, int Max)\n{\n    /// <summary>The blocks in it.</summary>\n    public int Length => Max - Min;\n}\n"),
            ("tools/geom-api.tsv", "# member\thome\tpurpose\tdebt\nSpan\tA1\tA half open run of blocks on one axis.\t\n"));
        var (code, output) = fixture.Run("gate", "kernel");

        await Assert.That(code).IsEqualTo(1);
        await Assert.That(output).Contains("Span.Length has no line in tools/geom-api.tsv");
    }

    [Test]
    public async Task A_trace_answers_a_table_with_its_count_and_changes_nothing()
    {
        using var fixture = Fixture.Of(
            ("src/PgmStudio.Build/Lay/Pond.cs", "namespace PgmStudio.Build;\npublic static class Pond { public static void Fill(dynamic world) { world.SetBlock(1, 2, 3, 9); world.SetBlock(1, 3, 3, 9); } }\n"));
        var (code, output) = fixture.Run("trace", "calls", "SetBlock");

        await Assert.That(code).IsEqualTo(0);
        await Assert.That(output).Contains("src/PgmStudio.Build/Lay/Pond.cs\t2\tPond.Fill\tworld.SetBlock(1, 2, 3, 9)");
        await Assert.That(output).Contains("2 row(s) in 1 file(s)");
        await Assert.That(Directory.Exists(Path.Combine(fixture.Root, "tools", "debts"))).IsFalse();
    }
}
