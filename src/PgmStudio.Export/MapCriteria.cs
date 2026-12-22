using PgmStudio.Build.Builder;
using PgmStudio.Analysis.Playability;
using PgmStudio.Build.Sketch;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>Every criterion of the catalogue judged on one built map, and the walk check that raises each failing one as a finding.</summary>
public static class MapCriteria
{
    /// <summary>The symmetry a layout was built to: its setup's mirror, else the intent's.</summary>
    public static Fold? LaidTo(string? layoutJson, MapIntent intent) =>
        (layoutJson is null ? null : SketchLayout.Stated(layoutJson)?.Setup)?.Fold ?? intent.Symmetry;

    /// <summary>What the criteria read of a built world, walked over <paramref name="ground"/>.</summary>
    public static Space SpaceOf(BuiltWorld built, WalkGround ground, Fold? laidTo) =>
        new(built.Provenance, built.World, ground, built.Regions, built.Standing, built.Surface, laidTo);

    /// <summary>Every failing judgement with a verdict that the build did not already report.</summary>
    [Check(CheckStation.Walk, Gate = "criteria", Order = 4)]
    public static IEnumerable<Finding> Failing(MapWalk walk) =>
        walk.BuiltWorld is not { } built ? Findings.None
        : CriteriaCatalogue.Judge(SpaceOf(built, walk.Ground, walk.LaidTo))
            .Where(judgement => !judgement.Met && judgement.Criterion.Verdict is not null)
            .Select(judgement => judgement.Raised())
            .Where(finding => !built.Dressing.Declines.Any(said => said.Rule == finding.Rule && said.SubjectIds.SequenceEqual(finding.SubjectIds)));
}
