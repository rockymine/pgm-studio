using PgmStudio.Geom;
using System.Reflection;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The build record stores what stands where and nothing else; a new store or claim field fails here.</summary>
public class RecordShapeTests
{
    private static readonly string[] Stores = ["_open", "_placing", "_stack", "_steps"];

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
            new Dictionary<(int X, int Z), CourseSet> { [(0, 0)] = CourseSet.Span(4, 4) }) { Thing = "meadow", Part = "surface" });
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
    public async Task A_step_is_its_name_kind_courses_maker_hold_claims_removed_blocks_and_placements()
    {
        var fields = typeof(BuildStep).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.SetMethod is not null)
            .Select(property => property.Name).Order(StringComparer.Ordinal).ToList();
        await Assert.That(fields).IsEquivalentTo(new[] { "Courses", "Hold", "Kind", "Part", "Placements", "Reach", "Removed", "Sides", "Stacks", "Stage", "Thing" });
    }

    [Test]
    public async Task A_placement_is_its_thing_recipe_and_frame_and_survives_the_file()
    {
        var fields = typeof(ThingPlacement).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(property => property.Name).Order(StringComparer.Ordinal).ToList();
        await Assert.That(fields).IsEquivalentTo(new[] { "Frame", "Recipe", "Thing" });

        var tree = new StampId(PgmStudio.Vocabulary.ThingKinds.Tree, "oak-1", 0);
        var provenance = new WorldProvenance();
        provenance.Claim([(0, 0)], new Dictionary<(int X, int Z), CourseSet> { [(0, 0)] = CourseSet.Span(5, 9) }, tree);
        provenance.Place(new ThingPlacement(tree, "oak-great-3", new Frame((0, 0), Turn.Clockwise)));
        provenance.AddStep(new BuildStep(PgmStudio.Vocabulary.BuildStepKinds.Props, PgmStudio.Vocabulary.BuildStepKinds.Props,
            new Dictionary<(int X, int Z), CourseSet> { [(0, 0)] = CourseSet.Span(5, 9) }));
        var dir = Path.Combine(Path.GetTempPath(), "record-placed-" + Guid.NewGuid().ToString("N"));
        try
        {
            WorldProvenanceFile.Write(provenance, dir);
            var read = WorldProvenanceFile.TryRead(dir)!;
            await Assert.That(read.Placements.ToList()).IsEquivalentTo(new[] { new ThingPlacement(tree, "oak-great-3", new Frame((0, 0), Turn.Clockwise)) });
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    private static List<string> Declared(Type type) => [.. type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
        .Where(property => property.GetMethod?.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)) == true)
        .Select(property => property.Name).Order(StringComparer.Ordinal)];

    [Test]
    public async Task A_recipe_is_its_parts_and_a_part_its_blocks_or_a_recipe_set_in()
    {
        await Assert.That(Declared(typeof(PgmStudio.Build.Stamping.Stamp))).IsEquivalentTo(new[] { "Parts" });
        await Assert.That(Declared(typeof(PgmStudio.Build.Stamping.StampPiece))).IsEquivalentTo(new[] { "Name" });
        await Assert.That(Declared(typeof(PgmStudio.Build.Stamping.StampPart))).IsEquivalentTo(new[] { "Blocks", "Tiles" });
        await Assert.That(Declared(typeof(PgmStudio.Build.Stamping.Placement))).IsEquivalentTo(new[] { "Frame", "Height", "Thing" });
        await Assert.That(Declared(typeof(PgmStudio.Build.Stamping.StampInStamp))).IsEquivalentTo(new[] { "Frame", "Inner", "Thing", "Y" });
    }
}
