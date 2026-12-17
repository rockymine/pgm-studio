using System.Reflection;
using PgmStudio.World;

namespace PgmStudio.Build.Tests;

/// <summary>The build record stores what stands where and nothing else; a new store or claim field fails here.</summary>
public class RecordShapeTests
{
    // Paint, routes and clips still await folding into the claims; each fold strikes its line.
    private static readonly string[] Stores =
        ["_open", "_stack", "_steps", "_paint", "_routes", "_clips"];

    [Test]
    public async Task The_record_keeps_only_its_named_stores()
    {
        var fields = typeof(WorldProvenance).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Select(field => field.Name).Order(StringComparer.Ordinal).ToList();
        await Assert.That(fields).IsEquivalentTo(Stores.Order(StringComparer.Ordinal).ToList());
    }

    [Test]
    public async Task A_claim_is_its_pass_owner_courses_and_part()
    {
        var fields = typeof(ColumnClaim).GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property.GetMethod?.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)) == true)
            .Select(property => property.Name).Order(StringComparer.Ordinal).ToList();
        await Assert.That(fields).IsEquivalentTo(new[] { "Courses", "Owner", "Part", "Pass" });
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
