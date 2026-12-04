using PgmStudio.Domain;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Dressing;
using PgmStudio.Minecraft.Stamping;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

/// <summary>The checks of a built world that read the build record: a stroke's material lies under no building
/// inside the outer ring of its footprint (<c>DR-INSIDE</c>).</summary>
public sealed class WorldChecksTests
{
    private static readonly StampId House = new(PropKinds.House, "h", 0);

    // A house claiming x and z 0..4, and one stroke image paving the given courses.
    private static BuiltWorld Built(params (int X, int Z)[] paved)
    {
        var provenance = new WorldProvenance();
        provenance.ClaimRect(-10, -10, 10, 10, ProvenancePass.Ground);
        provenance.ClaimRect(0, 0, 4, 4, ProvenancePass.Structure, House);
        provenance.AddRoute(new ProvenanceRoute(new StampId(PropKinds.Stroke, "lane", 0), true,
            [(-6, 2), (6, 2)], [.. paved.Select(cell => (cell.X, 7, cell.Z))]));
        return new BuiltWorld(new VoxelWorld(), 0, 8, 0, new MapIntent(), provenance, RoomShells.BuiltIn);
    }

    [Test]
    public async Task A_course_paved_inside_a_house_is_a_complaint_with_its_coordinates()
    {
        var findings = WorldChecks.StrokesStayOutOfBuildings(Built((2, 2), (3, 1))).ToList();

        await Assert.That(findings.Select(finding => finding.Rule).Distinct()).IsEquivalentTo(new[] { DressingRules.StrokeInBuilding });
        await Assert.That(findings.All(finding => finding.Severity == Severity.Complaint)).IsTrue();
        await Assert.That(findings.Select(finding => finding.Message)).IsEquivalentTo(new[]
        {
            "stroke 'lane' lays its material at (2, 2) inside building 'h'",
            "stroke 'lane' lays its material at (3, 1) inside building 'h'",
        });
        await Assert.That(findings[0].SubjectIds).IsEquivalentTo(new[] { "lane", "h" });
    }

    [Test]
    public async Task A_course_at_the_edge_of_a_house_or_beside_it_is_allowed()
    {
        await Assert.That(WorldChecks.StrokesStayOutOfBuildings(Built((0, 2), (4, 2), (-1, 2), (5, 2), (2, 0))))
            .IsEmpty();
    }

    [Test]
    public async Task The_world_station_runs_the_check()
    {
        var findings = Checks.Run(CheckStation.World, Built((2, 2)));

        await Assert.That(findings.Any(finding => finding.Rule == DressingRules.StrokeInBuilding)).IsTrue();
    }
}
