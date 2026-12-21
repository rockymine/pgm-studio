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
        : CriteriaCatalogue.Judge(built.World, built.Provenance, built.ResolvedIntent, built.Surface, built.Dressing.Routes, walk.Ground, walk.LaidTo).Judgements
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
