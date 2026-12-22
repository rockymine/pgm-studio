using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>A layout whose symmetry centre carries blocks between blocks is refused, and every other centre is not.</summary>
public sealed class SketchCentreTests
{
    [Test]
    [Arguments("rot_90", 0, 0.5, true)]
    [Arguments("mirror_d1", 0.5, 0, true)]
    [Arguments("mirror_d2", 0, 0.5, true)]
    [Arguments("rot_90", 0.5, 0.5, false)]
    [Arguments("rot_180", 0, 0.5, false)]
    [Arguments("mirror_x", 0, 0.5, false)]
    [Arguments("mirror_z", 0.5, 0, false)]
    public async Task A_centre_one_block_by_two_is_refused_where_the_copies_cannot_line_up(
        string mirror, double centerX, double centerZ, bool refused)
    {
        var layout = new TestBoard(mirror, centerX: centerX, centerZ: centerZ).Land(5, 5, 25, 15, 12).Layout();

        var findings = SketchLayoutCheck.Check(layout, LayoutReading.Document)
            .Where(finding => finding.Rule == SketchRules.CentreSplitsBlocks).ToList();

        await Assert.That(findings.Count).IsEqualTo(refused ? 1 : 0);
        await Assert.That(findings.All(finding => finding.Severity == Severity.Refusal && finding.Field == "setup.center")).IsTrue();
    }
}
