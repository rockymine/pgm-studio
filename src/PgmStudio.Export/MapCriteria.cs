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
    /// <summary>A criterion the built map is judged by is not met at the blocks the finding names.</summary>
    /// <remarks>Change the shapes or the game settings until the blocks the finding names meet the criterion it
    /// names.</remarks>
    [Rule(RuleCategory.Unplayable, RuleConcern.World)]
    public const string Unmet = "CR1";

    /// <summary>Every judgement of the catalogue on <paramref name="built"/>, with the middle front read.</summary>
    /// <param name="built">The built map.</param>
    /// <param name="onFoot">The ground walked.</param>
    /// <param name="laidTo">The symmetry the world was built to, or null.</param>
    public static (IReadOnlyList<Judgement> Judgements, ZoneFront.Reading? Front) Judge(BuiltWorld built, WalkGround onFoot, SymmetryFrame? laidTo)
    {
        var record = built.Provenance;
        var statements = ZoneStatements.Of(built.ResolvedIntent);
        var reached = OnFoot.Reached(statements.Spawns ?? [], onFoot);
        var walked = reached.Where(place => place.Value == 0).Select(place => place.Key).ToHashSet();
        var places = reached.Keys.ToHashSet();
        var (zones, front) = BuildZoneCriteria.Judge(built.World, record, statements, onFoot);
        return (
        [
            .. RecordCriteria.Judge(record),
            .. BlockCriteria.Judge(built.World, record),
            .. PieceCriteria.Judge(built.World, record),
            .. HouseCriteria.Judge(built.World, record, onFoot, places),
            .. ObserverCriteria.Judge(record),
            .. EnclosureCriteria.Judge(record),
            .. ChestCriteria.Judge(built.World),
            .. SymmetryCriteria.Judge(built.World, record, laidTo),
            .. PathCriteria.Judge(record, built.Dressing.Routes),
            .. WoolRoomCriteria.Judge(built.World, record, statements.Floor, places, onFoot),
            .. SpawnCriteria.Judge(record, built.ResolvedIntent, onFoot),
            .. WallCriteria.Judge(record, onFoot),
            .. NeckCriteria.Judge(built.World, record, built.ResolvedIntent, statements.Zone, onFoot),
            .. GroundCriteria.Judge(built.Surface, record),
            .. PlacementCriteria.Judge(record),
            .. PieceCriteria.Unreached(record, onFoot, walked),
            .. zones,
            .. StatementCriteria.Judge(built.ResolvedIntent),
            .. SpacingCriteria.Judge(built.World, record, built.ResolvedIntent, onFoot, built.Dressing.Routes),
            .. AlignmentCriteria.Judge(record, built.ResolvedIntent),
            .. GoalSightCriteria.Judge(built.World, record, built.ResolvedIntent, onFoot),
        ], front);
    }

    /// <summary>The symmetry a layout was built to: its setup's mirror, else the intent's.</summary>
    public static SymmetryFrame? LaidTo(string? layoutJson, MapIntent intent)
    {
        var setup = layoutJson is null ? null : SketchLayout.Stated(layoutJson)?.Setup;
        return setup?.MirrorMode is { Length: > 0 } mode
            ? new SymmetryFrame { Mode = mode, CenterX = setup.Center?.Cx ?? 0, CenterZ = setup.Center?.Cz ?? 0 }
            : intent.Symmetry;
    }

    /// <summary>Every failing judgement with a verdict, citing its criterion's rule or <see cref="Unmet"/>.</summary>
    [Check(CheckStation.Walk, Gate = "criteria", Order = 4)]
    public static IEnumerable<Finding> Failing(MapWalk walk) =>
        walk.BuiltWorld is not { } built ? Findings.None
        : Judge(built, walk.Ground, walk.LaidTo).Judgements
            .Where(judgement => !judgement.Met && judgement.Criterion.Verdict is not null)
            .Select(Finding);

    /// <summary>The finding <paramref name="judgement"/> raises.</summary>
    public static Finding Finding(Judgement judgement)
    {
        var criterion = judgement.Criterion;
        var blocks = judgement.Blocks;
        var where = blocks.Count == 0 ? ""
            : $", {blocks.Count} blocks from ({blocks.Min(block => block.X)}, {blocks.Min(block => block.Y)}, {blocks.Min(block => block.Z)})"
              + $" to ({blocks.Max(block => block.X)}, {blocks.Max(block => block.Y)}, {blocks.Max(block => block.Z)})";
        return new Finding(criterion.Rule ?? Unmet,
            $"{criterion.Name} fails {judgement.Subject}{where}"
            + (judgement.Step is { } step ? $", laid by {step}" : "") + (judgement.Says is { } says ? $": {says}" : ""),
            criterion.Verdict ?? Severity.Complaint, Subjects: [judgement.Subject]);
    }
}
