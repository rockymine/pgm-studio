using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;

namespace PgmStudio.Analysis.Scan;

using Dict = Dictionary<string, object?>;

/// <summary>The walk checks of a map that ships its own world.</summary>
public static class ImportedWalk
{
    /// <summary>What the checks raise, in order; a map never scanned has no <paramref name="uneditable"/> columns.</summary>
    public static Findings Of(
        Dict doc, IRegionReader regions, WalkGround ground, Columns? uneditable, Findings unbreakable, IReadOnlyList<NavPoint>? declared = null) => new(
    [
        .. Traversability.Check(doc, regions, ground, declared).Findings,
        .. KitReach.Check(doc, regions, ground, declared).Findings.Where(finding => finding.Rule == ObjectiveRules.WoolBeyondTheKit),
        .. uneditable is not null && ground.Ground.Count > 0 ? DeadGround.Check(uneditable, ground, doc, regions) : Findings.None,
        .. unbreakable,
    ]);
}
