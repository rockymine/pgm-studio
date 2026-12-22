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
    /// <summary>What the criteria read of a built world, walked over <paramref name="ground"/>.</summary>
    public static Space SpaceOf(BuiltWorld built, WalkGround ground) =>
        new(built.Provenance, built.World, ground, built.Regions, built.Standing, built.Surface, built.Intent.Symmetry);

    /// <summary>What the built map breaks of the criteria on where a goal stands and what it keeps.</summary>
    public static IEnumerable<Finding> OfGoals(BuiltWorld built) =>
        CriteriaCatalogue.Judge(new Space(built.Provenance, built.World, Standing: built.Standing), [.. GoalPlaceCriteria.All, .. GoalBlockCriteria.All])
            .Where(judgement => !judgement.Met).Select(judgement => judgement.Raised());

    /// <summary>Every failing judgement with a verdict that the build did not already report.</summary>
    [Check(CheckStation.Walk, Gate = "criteria", Order = 4)]
    public static IEnumerable<Finding> Failing(MapWalk walk) =>
        walk.BuiltWorld is not { } built ? Findings.None
        : CriteriaCatalogue.Judge(SpaceOf(built, walk.Ground))
            .Where(judgement => !judgement.Met && judgement.Criterion.Verdict is not null)
            .Select(judgement => judgement.Raised())
            .Where(finding => !built.Dressing.Declines.Any(said => said.Rule == finding.Rule && said.SubjectIds.SequenceEqual(finding.SubjectIds)));
}
