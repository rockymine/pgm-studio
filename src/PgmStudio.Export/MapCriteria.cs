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
    /// <summary>The gate every refusing criterion answers under.</summary>
    public const string CannotBePlayed = "the map cannot be played";

    /// <summary>The criteria without a verdict whose failing judgements an export still raises, as reports.</summary>
    public static readonly IReadOnlyList<Criterion> Reported = [GoalGroundCriteria.MonumentOverPlate, GoalGroundCriteria.MonumentOnSolidGround];

    /// <summary>Every failing judgement that refuses the map, or the refusal that ended its build.</summary>
    [Check(CheckStation.Walk, Gate = CannotBePlayed, Order = 0)]
    public static IEnumerable<Finding> Refusing(MapWalk walk) =>
        walk.BuiltWorld?.Ended is { } ended ? ended.Findings : Failing(walk, criterion => criterion.Verdict == Severity.Refusal);

    /// <summary>Every wool room is found and stood at, its walk to open sky asked where no enclosure laid its roof.</summary>
    [Check(CheckStation.Walk, Gate = "goals are found", Order = 1)]
    public static IEnumerable<Finding> GoalsAreFound(MapWalk walk) =>
        walk is not { Space: { } space, BuiltWorld: { Ended: null, Intent.Wools: { Count: > 0 } wools } } ? Findings.None
        :
        [
            .. from wool in wools
               from criterion in GoalSightCriteria.OfRooms
               from judgement in Judge.Ask(space, criterion, wool.Stamp)
               where !judgement.Met
               select (judgement with { Subject = Subject.Region(wool.Id) }).Raised(),
        ];

    /// <summary>Every other failing judgement with a verdict or of <see cref="Reported"/> that the build did not already report.</summary>
    [Check(CheckStation.Walk, Gate = "criteria", Order = 2)]
    public static IEnumerable<Finding> Failing(MapWalk walk) => Failing(walk, criterion => criterion.Verdict is not (null or Severity.Refusal) || Reported.Contains(criterion));

    /// <summary>The block rules let every goal be broken where it stands.</summary>
    [Check(CheckStation.Walk, Gate = "a goal cannot be broken", Order = 3)]
    public static IEnumerable<Finding> GoalsBreak(MapWalk walk) => walk.Unbreakable ?? Findings.None;

    /// <summary>What the built map breaks of the criteria on where a goal stands and what it keeps.</summary>
    public static IEnumerable<Finding> OfGoals(BuiltWorld built) =>
        Of(built, [.. GoalPlaceCriteria.All, .. VoidGoalCriteria.All, .. GoalBlockCriteria.All, GoalGroundCriteria.WoolMonumentOverGround, HeightCriteria.GoalUnderCeiling, HeightCriteria.GoalKeepsFloat, SizeCriteria.PieceInsideWorld]);

    /// <summary>What the built map breaks of the criteria on how a room meets the ground beside it.</summary>
    public static IEnumerable<Finding> OfRooms(BuiltWorld built) => Of(built, [HeightCriteria.SpawnLevelWithGround, HeightCriteria.WoolRoomLevelWithGround]);

    private static IEnumerable<Finding> Of(BuiltWorld built, IReadOnlyList<Criterion> criteria) => built.Ended is not null ? []
        : CriteriaCatalogue.Judge(new Space(built.Provenance, built.World, Standing: built.Standing, Layout: built.Stated), criteria)
            .Where(judgement => !judgement.Met).Select(judgement => judgement.Raised());

    private static IEnumerable<Finding> Failing(MapWalk walk, Func<Criterion, bool> asked) =>
        walk is not { Space: { } space, BuiltWorld: { Ended: null } built } ? Findings.None
        : CriteriaCatalogue.Judge(space, [.. CriteriaCatalogue.All.Where(asked)])
            .Where(judgement => !judgement.Met)
            .Select(judgement => judgement.Raised())
            .Where(finding => !built.Dressing.Declines.Any(said => said.Key == finding.Key && said.SubjectIds.SequenceEqual(finding.SubjectIds)));
}
