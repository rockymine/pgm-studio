using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Intent;

/// <summary>What the play pieces of an intent break by themselves; a unit is asked once, by its authored image.</summary>
public static class IntentCheck
{
    /// <summary>What the intent's play pieces break.</summary>
    public static Findings Check(MapIntent intent)
    {
        var symmetry = intent.Symmetry;
        var wools = intent.Wools ?? [];
        var goals = intent.Destroyables ?? [];
        var cores = intent.Cores ?? [];
        var findings = new List<Finding>();

        findings.AddRange(FieldCheck.Of(IntentFields.Rows, intent));
        findings.AddRange(ScoringCheck.Check(intent));

        foreach (var goal in goals.Where(goal => Authored(goal.Stamp)))
        {
            var extent = goal.Extent;
            if (!goal.Seal && extent.Longest > ObjectiveFootprint.LargestStampedSide)
                findings.Add(new Finding(ObjectiveRules.LargerThanThePresets,
                    $"monument '{goal.Id}' is {Spoken(extent)}, more than "
                    + $"{ObjectiveFootprint.LargestStampedSide} blocks along a side, and is not a seal",
                    Severity.Complaint, Subjects: [goal.Id], Measured: new Measurement(extent.Longest, High: ObjectiveFootprint.LargestStampedSide)));
            if (goal.BedrockCore is { } core && !core.StrictlyInside(extent))
                findings.Add(new Finding(ObjectiveRules.CoreOnTheFace,
                    $"monument '{goal.Id}' is {Spoken(extent)} around a bedrock core of {core.Width} by {core.Height} by "
                    + $"{core.Depth}, which " + (core.Within(extent) ? "touches its face" : "leaves none of it to break"),
                    core.Within(extent) ? Severity.Complaint : Severity.Refusal, Subjects: [goal.Id]));
            if (goal.Float > ObjectiveDefaults.MaxFloat)
                findings.Add(new Finding(ObjectiveRules.FloatCap,
                    $"monument '{goal.Id}' has a float of {goal.Float} blocks, more than {ObjectiveDefaults.MaxFloat} blocks",
                    Severity.Complaint, Subjects: [goal.Id]));
        }

        foreach (var core in cores.Where(core => Authored(core.Stamp)))
        {
            if (core.Float > ObjectiveDefaults.MaxFloat)
                findings.Add(new Finding(ObjectiveRules.FloatCap,
                    $"core '{core.Id}' has a float of {core.Float} blocks, more than {ObjectiveDefaults.MaxFloat} blocks",
                    Severity.Complaint, Subjects: [core.Id]));
            if (core.Lava < ObjectiveDefaults.MinCoreLava || core.Lava > ObjectiveDefaults.MaxCoreLava)
                findings.Add(new Finding(ObjectiveRules.Casing,
                    $"core '{core.Id}' has a lava footprint of {core.Lava} blocks, not between "
                    + $"{ObjectiveDefaults.MinCoreLava} and {ObjectiveDefaults.MaxCoreLava} blocks",
                    Severity.Complaint, Subjects: [core.Id]));
            if (core.LavaHeight < ObjectiveDefaults.MinCoreLavaHeight || core.LavaHeight > ObjectiveDefaults.MaxCoreLavaHeight)
                findings.Add(new Finding(ObjectiveRules.Casing,
                    $"core '{core.Id}' has a lava height of {core.LavaHeight} blocks, not between "
                    + $"{ObjectiveDefaults.MinCoreLavaHeight} and {ObjectiveDefaults.MaxCoreLavaHeight} blocks",
                    Severity.Complaint, Subjects: [core.Id]));
        }

        var teams = Teams(intent);
        if (teams != 2)
            foreach (var (kind, count) in new[] { ("monuments", goals.Count), ("cores", cores.Count) })
                if (count > 0)
                    findings.Add(new Finding(ObjectiveRules.TwoTeamOnly,
                        $"the map has {kind} and {Wording.Count(teams, "team")}, not 2"));

        foreach (var spawn in intent.Spawns.Where(spawn => Authored(spawn.Stamp) && spawn.Protection.Count > 0))
            if (symmetry is not null && !AtBack(spawn.Point, spawn.Protection[0].Bounds, symmetry))
                findings.Add(new Finding(LayoutRules.SpawnAtBack,
                    $"spawn '{spawn.Id}' at ({spawn.Point.X:0.#}, {spawn.Point.Z:0.#}) stands in the half of its region "
                    + "closer to the symmetry centre", Severity.Complaint, Subjects: [spawn.Id]));

        var rooms = intent.Spawns.Where(spawn => Authored(spawn.Stamp)).Select(spawn => (spawn.Id, spawn.Protection, spawn.House))
            .Concat(wools.Where(wool => Authored(wool.Stamp)).Select(wool => (wool.Id, wool.Protection, wool.House)));
        foreach (var (id, protection, house) in rooms)
        {
            if (house?.Bounds is { } building && RegionSpan.Blocks(building).LongSide > RoomFrames.FootprintCap)
                findings.Add(new Finding(LayoutRules.BuildingFootprint,
                    $"the building of '{id}' is {Spoken(building)} blocks, more than {RoomFrames.FootprintCap} by "
                    + $"{RoomFrames.FootprintCap} blocks", Severity.Complaint, Subjects: [id]));
            foreach (var region in protection)
            {
                var blocks = RegionSpan.Blocks(region.Bounds);
                if (blocks.ShortSide <= RoomFrames.RegionCapAcross && blocks.LongSide <= RoomFrames.RegionCapAlong)
                    continue;
                findings.Add(new Finding(LayoutRules.RoomRegionSize,
                    $"the region of '{id}' is {Spoken(region.Bounds)} blocks, more than {RoomFrames.RegionCapAcross} by "
                    + $"{RoomFrames.RegionCapAlong} blocks", Severity.Complaint, Subjects: [id]));
            }
        }
        return findings;
    }

    /// <summary>How many teams the map plays: the ones it states, else as many as its symmetry has images.</summary>
    public static int Teams(MapIntent intent) =>
        intent.Teams is { Count: > 0 } stated ? stated.Count : (intent.Symmetry ?? Fold.None).Order;

    /// <summary>Whether a piece is the one the author placed, not a copy of the symmetry.</summary>
    internal static bool Authored(PieceId stamp) => string.IsNullOrEmpty(stamp.Kind) || stamp.Image == 0;

    private static bool AtBack(Pt point, Rectangle region, Fold symmetry)
    {
        var alongZ = region.MaxZ - region.MinZ >= region.MaxX - region.MinX;
        var (at, middle, centre) = alongZ
            ? (point.Z, (region.MinZ + region.MaxZ) / 2, symmetry.CenterZ)
            : (point.X, (region.MinX + region.MaxX) / 2, symmetry.CenterX);
        return Math.Abs(at - centre) >= Math.Abs(middle - centre);
    }

    /// <summary>An area's two spans as a message says them: its width by its depth.</summary>
    public static string Spoken(Rectangle area) => $"{area.MaxX - area.MinX:0.#} by {area.MaxZ - area.MinZ:0.#}";

    private static string Spoken(BlockSize size) => $"{size.Width} by {size.Height} by {size.Depth}";
}
