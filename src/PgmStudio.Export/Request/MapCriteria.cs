using PgmStudio.Build.Builder;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>Every criterion of the catalogue judged on one built map, each failing judgement raised as a finding.</summary>
public static class MapCriteria
{
    /// <summary>What a finished map breaks: every failing criterion, and every goal the block rules keep from being broken.</summary>
    public static Findings Of(MapWalk walk) => Of(walk, Judged(walk));

    /// <summary>What a finished map breaks, read from <paramref name="judged"/>, every judgement on it.</summary>
    public static Findings Of(MapWalk walk, IReadOnlyList<Judgement> judged) => new([.. Failing(walk, judged), .. WoolRooms(walk), .. walk.Unbreakable ?? Findings.None]);

    /// <summary>Every judgement of the catalogue on a finished map, met or not; none where the build ended early.</summary>
    public static IReadOnlyList<Judgement> Judged(MapWalk walk) =>
        walk is { Space: { } space, BuiltWorld.Ended: null } ? CriteriaCatalogue.Judge(space) : [];

    /// <summary>Every failing judgement the build did not already name, as a report where its criterion has no verdict.</summary>
    public static IEnumerable<Finding> Failing(MapWalk walk) => Failing(walk, Judged(walk));

    private static IEnumerable<Finding> Failing(MapWalk walk, IReadOnlyList<Judgement> judged) =>
        walk.BuiltWorld is not { } built ? []
        : judged
            .Where(judgement => !judgement.Met)
            .Select(judgement => judgement.Raised())
            .Where(finding => !built.Declines.Any(said => said.Key == finding.Key && said.SubjectIds.SequenceEqual(finding.SubjectIds)));

    /// <summary>What the built map breaks of the criteria on where a goal stands and what it keeps.</summary>
    public static IEnumerable<Finding> OfGoals(BuiltWorld built) =>
        Of(built, [.. GoalPlaceCriteria.All, .. VoidGoalCriteria.All, .. GoalBlockCriteria.All, GoalGroundCriteria.WoolMonumentOverGround, HeightCriteria.GoalUnderCeiling, HeightCriteria.GoalKeepsFloat, SizeCriteria.PieceInsideWorld]);

    /// <summary>What the built map breaks of the criteria on how a room meets the ground beside it.</summary>
    public static IEnumerable<Finding> OfRooms(BuiltWorld built) => Of(built, [HeightCriteria.SpawnLevelWithGround, HeightCriteria.WoolRoomLevelWithGround]);

    private static IEnumerable<Finding> Of(BuiltWorld built, IReadOnlyList<Criterion> criteria) => built.Ended is not null ? []
        : CriteriaCatalogue.Judge(new Space(built.Provenance, built.World, Standing: built.Standing, Layout: built.Stated), criteria)
            .Where(judgement => !judgement.Met).Select(judgement => judgement.Raised());

    private static IEnumerable<Finding> WoolRooms(MapWalk walk) =>
        walk is not { Space: { } space, BuiltWorld: { Ended: null, Intent.Wools: { Count: > 0 } wools } } ? Findings.None
        :
        [
            .. from wool in wools
               from criterion in GoalSightCriteria.OfRooms
               from judgement in Judge.Ask(space, criterion, wool.Stamp.For(PieceKinds.House))
               where !judgement.Met
               select (judgement with { Subject = Subject.Region(wool.Id) }).Raised(),
        ];
}
