using PgmStudio.Analysis.Playability;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Scan;

using Dict = Dictionary<string, object?>;

/// <summary>The walk checks of a map that ships its own world.</summary>
public static class ImportedWalk
{
    /// <summary>Each check's gate with what it raised, in order.</summary>
    /// <param name="doc">The map document.</param>
    /// <param name="ground">The walked ground of the scanned world.</param>
    /// <param name="zones">The edit read of the world, or null where never scanned.</param>
    /// <param name="declared">Goals the document cannot carry yet, or null.</param>
    public static IReadOnlyList<(string Gate, Findings Findings)> Checks(
        Dict doc, WalkGround ground, Editability.Result? zones, IReadOnlyList<NavPoint>? declared = null) =>
    [
        ("not traversable", Traversability.Check(doc, ground, declared).Findings),
        ("kit reach", new Findings([.. KitReach.Check(doc, ground, declared).Findings.Where(finding => finding.Rule == ObjectiveRules.WoolBeyondTheKit)])),
        ("dead ground", zones is not null && ground.Ground.Count > 0 ? DeadGround.Check(zones, ground, doc) : Findings.None),
        ("a goal cannot be broken", zones is null ? Findings.None : GoalEdits.Check(doc, zones)),
    ];
}
