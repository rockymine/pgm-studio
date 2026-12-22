using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Editing;
using PgmStudio.Vocabulary;

namespace PgmStudio.Pgm.Authoring;

using Dict = Dictionary<string, object?>;

/// <summary>Keeps every hill, flag holder and score box whole on a map whose players may place or break blocks.</summary>
public static class GoalGuardGenerator
{
    /// <summary>The region holding every guarded box, and the stem of each box's own id.</summary>
    public const string RegionId = "unbreakable";
    private const string Message = "You may not edit an objective!";

    /// <summary>Writes one rule over the guarded boxes, or none where the map's own rule already forbids every edit.</summary>
    public static void Apply(Dict doc, MapIntent intent, Standing? standing = null)
    {
        standing ??= Standing.Stated(intent);
        Clear(doc);
        if (standing.Build is not { } build || build.ModeFor(intent) == BuildModes.Never) return;
        var ids = Guarded(intent, standing).Select((box, at) => ObjectiveRegion.Emit(doc, RegionId, box, $"{at + 1}")).ToList();
        if (ids.Count == 0) return;
        ZoneWriter.Rules(doc, RegionEditor.Gather(doc, RegionId, ids), new ZoneRules { Block = "never", EditMessage = Message });
    }

    private static IEnumerable<BlockCuboid> Guarded(MapIntent intent, Standing standing) =>
    [
        .. (intent.ControlPoints ?? []).Select(standing.PadOf).OfType<BlockCuboid>(),
        .. (intent.Flags ?? []).SelectMany(flag => flag.Posts).Select(standing.HolderOf),
        .. (intent.ScoreBoxes ?? []).Where(score => score.Box.Size.IsSolid).Select(standing.ShellOf),
    ];

    private static void Clear(Dict doc)
    {
        static bool Mine(string? id) => id == RegionId || id?.StartsWith(RegionId + "-", StringComparison.Ordinal) == true;
        var regions = DocAccess.Regions(doc);
        foreach (var id in regions.Keys.Where(Mine).ToList()) regions.Remove(id);
        if (doc.GetValueOrDefault("apply_rules") is List<object?> rules)
            rules.RemoveAll(rule => rule is Dict d && Mine(d.GetValueOrDefault("region") as string));
    }
}
