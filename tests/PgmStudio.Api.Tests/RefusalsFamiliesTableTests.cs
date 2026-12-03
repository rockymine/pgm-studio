using PgmStudio.Api.Endpoints;
using PgmStudio.Domain;

namespace PgmStudio.Api.Tests;

/// <summary><c>docs/refusals.md</c> carries the rule families as the catalogue writes them
/// (<see cref="RuleCatalog.FamiliesTable"/>), between its two <c>families</c> markers: the table is the code, so
/// a family added, moved or emptied fails here until the document says so. With <c>PGM_WRITE_DOCS=1</c> the test
/// writes the table instead of comparing it.</summary>
public sealed class RefusalsFamiliesTableTests
{
    private const string Opens = "<!-- families: generated from the rule catalogue by RefusalsFamiliesTableTests; PGM_WRITE_DOCS=1 rewrites it -->";
    private const string Closes = "<!-- /families -->";

    [Test]
    public async Task The_families_table_is_the_one_the_catalogue_writes()
    {
        var path = Refusals();
        var document = File.ReadAllText(path).Replace("\r\n", "\n");
        var opens = document.IndexOf(Opens, StringComparison.Ordinal);
        var closes = document.IndexOf(Closes, StringComparison.Ordinal);
        await Assert.That(opens).IsGreaterThanOrEqualTo(0).Because("refusals.md marks where the families table goes");
        await Assert.That(closes).IsGreaterThan(opens);

        var stated = document[(opens + Opens.Length)..closes].Trim('\n');
        var written = RuleCatalog.FamiliesTable(RulesEndpoint.Declaring).Replace("\r\n", "\n").TrimEnd('\n');
        if (Environment.GetEnvironmentVariable("PGM_WRITE_DOCS") == "1" && stated != written)
        {
            File.WriteAllText(path, document[..(opens + Opens.Length)] + "\n" + written + "\n" + document[closes..]);
            return;
        }
        await Assert.That(stated).IsEqualTo(written)
            .Because("the families table in docs/refusals.md is generated; run this test with PGM_WRITE_DOCS=1");
    }

    private static string Refusals()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null)
        {
            var candidate = Path.Combine(dir, "docs", "refusals.md");
            if (File.Exists(candidate)) return candidate;
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new FileNotFoundException("docs/refusals.md not found above the test binary");
    }
}
