using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Scan;

using Dict = Dictionary<string, object?>;

/// <summary>The walk checks of a map that ships its own world.</summary>
public static class ImportedWalk
{
    /// <summary>Each check's gate with what it raised, in order.</summary>
    /// <param name="doc">The map document.</param>
    /// <param name="regions">The regions of the document.</param>
    /// <param name="ground">The walked ground of the scanned world.</param>
    /// <param name="uneditable">The columns no player may edit, or null where never scanned.</param>
    /// <param name="unbreakable">The goals the block rules keep from being broken.</param>
    /// <param name="declared">Goals the document cannot carry yet, or null.</param>
    public static IReadOnlyList<(string Gate, Findings Findings)> Checks(
        Dict doc, IRegionReader regions, WalkGround ground, Columns? uneditable, Findings unbreakable, IReadOnlyList<NavPoint>? declared = null) =>
    [
        ("not traversable", Traversability.Check(doc, regions, ground, declared).Findings),
        ("kit reach", new Findings([.. KitReach.Check(doc, regions, ground, declared).Findings.Where(finding => finding.Rule == ObjectiveRules.WoolBeyondTheKit)])),
        ("dead ground", uneditable is not null && ground.Ground.Count > 0 ? DeadGround.Check(uneditable, ground, doc, regions) : Findings.None),
        ("a goal cannot be broken", unbreakable),
    ];
}
