using System.Reflection;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The build record stores what stands where and nothing else; a new store or claim field fails here.</summary>
public class RecordShapeTests
{
    private static readonly string[] Stores = ["_open", "_stack", "_steps"];

    [Test]
    public async Task The_record_keeps_only_its_named_stores()
    {
        var fields = typeof(WorldProvenance).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Select(field => field.Name).Order(StringComparer.Ordinal).ToList();
        await Assert.That(fields).IsEquivalentTo(Stores.Order(StringComparer.Ordinal).ToList());
    }

    [Test]
    public async Task The_record_file_holds_only_its_owners_and_its_steps()
    {
        var provenance = new WorldProvenance();
        provenance.AddStep(new BuildStep(PgmStudio.Vocabulary.BuildStepKinds.Paint, PgmStudio.Vocabulary.BuildStepKinds.Paint,
            new Dictionary<(int X, int Z), PgmStudio.Geom.CourseSet> { [(0, 0)] = PgmStudio.Geom.CourseSet.Span(4, 4) }) { Thing = "meadow", Part = "surface" });
        var dir = Path.Combine(Path.GetTempPath(), "record-shape-" + Guid.NewGuid().ToString("N"));
        try
        {
            WorldProvenanceFile.Write(provenance, dir);
            using var file = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "provenance.json")));
            var members = file.RootElement.EnumerateObject().Select(member => member.Name).Order(StringComparer.Ordinal).ToList();
            await Assert.That(members).IsEquivalentTo(new[] { "owners", "steps" });
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Test]
    public async Task A_claim_is_its_owner_courses_and_part()
    {
        var fields = typeof(ColumnClaim).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.GetMethod?.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)) == true)
            .Select(property => property.Name).Order(StringComparer.Ordinal).ToList();
        await Assert.That(fields).IsEquivalentTo(new[] { "Courses", "Owner", "Part" });
    }

    [Test]
    public async Task A_step_is_its_name_kind_courses_maker_hold_claims_and_removed_blocks()
    {
        var fields = typeof(BuildStep).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.SetMethod is not null)
            .Select(property => property.Name).Order(StringComparer.Ordinal).ToList();
        await Assert.That(fields).IsEquivalentTo(new[] { "Courses", "Hold", "Kind", "Part", "Reach", "Removed", "Sides", "Stacks", "Stage", "Thing" });
    }
}
