using PgmStudio.Analysis.Playability;
using PgmStudio.Build.Sketch;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>Every criterion of the catalogue judged on one built map, and the walk check that raises each failing one as a finding.</summary>
public static class MapCriteria
{
    /// <summary>The symmetry a layout was built to: its setup's mirror, else the intent's.</summary>
    public static SymmetryFrame? LaidTo(string? layoutJson, MapIntent intent)
    {
        var setup = layoutJson is null ? null : SketchLayout.Stated(layoutJson)?.Setup;
        return setup?.MirrorMode is { Length: > 0 } mode
            ? new SymmetryFrame { Mode = mode, CenterX = setup.Center?.Cx ?? 0, CenterZ = setup.Center?.Cz ?? 0 }
            : intent.Symmetry;
    }

    /// <summary>Every failing judgement with a verdict that the build did not already report.</summary>
    [Check(CheckStation.Walk, Gate = "criteria", Order = 4)]
    public static IEnumerable<Finding> Failing(MapWalk walk) =>
        walk.BuiltWorld is not { } built ? Findings.None
        : CriteriaCatalogue.Judge(built.World, built.Provenance, built.ResolvedIntent, built.Surface, walk.Ground, walk.LaidTo, built.Regions).Judgements
            .Where(judgement => !judgement.Met && judgement.Criterion.Verdict is not null)
            .Select(judgement => judgement.Raised())
            .Where(finding => !built.Dressing.Declines.Any(said => said.Rule == finding.Rule && said.SubjectIds.SequenceEqual(finding.SubjectIds)));
}
