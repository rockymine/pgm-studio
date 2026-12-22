using PgmStudio.Build.Builder;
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

/// <summary>Every criterion of the catalogue judged on one built map, and the walk checks that raise each failing one as a finding.</summary>
public static class MapCriteria
{
    /// <summary>The symmetry a layout was built to: its setup's mirror, else the intent's.</summary>
    public static Fold? LaidTo(string? layoutJson, MapIntent intent) =>
        (layoutJson is null ? null : SketchLayout.Stated(layoutJson)?.Setup)?.Fold ?? intent.Symmetry;

    /// <summary>Every failing judgement that refuses the map.</summary>
    [Check(CheckStation.Walk, Gate = "the map cannot be played", Order = 0)]
    public static IEnumerable<Finding> Refusing(MapWalk walk) => Failing(walk, verdict => verdict == Severity.Refusal);

    /// <summary>Every wool room is found and stood at, its walk to open sky asked where no enclosure laid its roof.</summary>
    [Check(CheckStation.Walk, Gate = "goals are found", Order = 1)]
    public static IEnumerable<Finding> GoalsAreFound(MapWalk walk) =>
        walk is not { Space: { } space, BuiltWorld.Intent.Wools: { Count: > 0 } wools } ? Findings.None
        :
        [
            .. from wool in wools
               from criterion in GoalSightCriteria.OfRooms
               from judgement in Judge.Ask(space, criterion, wool.Stamp)
               where !judgement.Met
               select (judgement with { Subject = Subject.Region(wool.Id) }).Raised(),
        ];

    /// <summary>Every other failing judgement with a verdict that the build did not already report.</summary>
    [Check(CheckStation.Walk, Gate = "criteria", Order = 2)]
    public static IEnumerable<Finding> Failing(MapWalk walk) => Failing(walk, verdict => verdict is not (null or Severity.Refusal));

    private static IEnumerable<Finding> Failing(MapWalk walk, Func<Severity?, bool> asked) =>
        walk is not { Space: { } space, BuiltWorld: { } built } ? Findings.None
        : CriteriaCatalogue.Judge(space, [.. CriteriaCatalogue.All.Where(criterion => asked(criterion.Verdict))])
            .Where(judgement => !judgement.Met)
            .Select(judgement => judgement.Raised())
            .Where(finding => !built.Dressing.Declines.Any(said => said.Rule == finding.Rule && said.SubjectIds.SequenceEqual(finding.SubjectIds)));
}
