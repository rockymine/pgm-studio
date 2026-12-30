using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What the rooms, monuments and cores an intent states break of the size, height and place criteria; each is asked once, by its authored image.</summary>
public static class StatedPieces
{
    /// <summary>What the stated pieces of <paramref name="intent"/> break.</summary>
    public static Findings Check(MapIntent intent, IReadOnlyList<StatedRule>? rules = null) =>
        new([.. StatedCheck.Of([.. Goals(intent), .. Rooms(intent)], intent.Symmetry, rules: rules), .. PointSizes(intent, rules), .. PointsSharing(intent, rules), .. BoxesOnPoints(intent, rules)]);

    private static IEnumerable<Finding> PointSizes(MapIntent intent, IReadOnlyList<StatedRule>? rules)
    {
        var hills = Stated(intent);
        return StatedCheck.Broken(PlayCriteria.PointSize, [.. hills.Select(hill => new StatedRect(LayoutRoles.StatedPointSize, ColumnRect.FromSize(0, 0, hill.Size, hill.Size)))], rules)
            .Select(broken => (broken.Judgement, Hill: hills[broken.At]))
            .Select(broken => broken.Judgement.Raised() with
            {
                Message = broken.Judgement.Noted($"{ScoringCheck.Name(broken.Hill)} is stated {broken.Hill.Size} blocks wide and built {broken.Hill.PadSize} blocks wide"),
                Subjects = [broken.Hill.Id],
            });
    }

    private static IEnumerable<Finding> PointsSharing(MapIntent intent, IReadOnlyList<StatedRule>? rules)
    {
        var hills = Stated(intent);
        return StatedCheck.Broken(PlayCriteria.PointsApart, [.. hills.Select(hill => Pad(LayoutRoles.ControlPad, hill))], rules)
            .Select(broken => (broken.Judgement, One: hills[broken.At], Other: hills[broken.Against!.Value]))
            .Select(broken => broken.Judgement.Raised() with
            {
                Message = broken.Judgement.Noted($"{ScoringCheck.Name(broken.One)} and {ScoringCheck.Name(broken.Other)} overlap"),
                Subjects = [broken.One.Id, broken.Other.Id], Against = broken.Other.Id,
            });
    }

    private static IEnumerable<Finding> BoxesOnPoints(MapIntent intent, IReadOnlyList<StatedRule>? rules)
    {
        var boxes = (intent.ScoreBoxes ?? []).Select((score, index) => (score.Box, Name: $"score box {index + 1}"))
            .Where(box => box.Box.Size.IsSolid).ToList();
        var hills = (intent.Played().ControlPoints ?? []).ToList();
        List<StatedRect> rects =
        [
            .. boxes.Select(box => new StatedRect(LayoutRoles.ScoreBoxPlan, box.Box.Footprint)),
            .. hills.Select(hill => Pad(LayoutRoles.ControlPad, hill)),
        ];
        return StatedCheck.Broken(PlayCriteria.ScoreBoxOffPoints, rects, rules)
            .Select(broken => (broken.Judgement, Box: boxes[broken.At], Hill: hills[broken.Against!.Value - boxes.Count]))
            .Select(broken => broken.Judgement.Raised() with
            {
                Message = broken.Judgement.Noted($"{broken.Box.Name} stands on {ScoringCheck.Name(broken.Hill)}"),
                Subjects = [broken.Box.Name, broken.Hill.Id], Against = broken.Hill.Id,
            });
    }

    private static List<ControlPointIntent> Stated(MapIntent intent) =>
        [.. (intent.Played().ControlPoints ?? []).Where(hill => hill.Stamp.Image == 0)];

    private static StatedRect Pad(string role, ControlPointIntent hill) =>
        new(role, ObjectiveFootprint.Anchored(hill.Anchor, ObjectiveFootprint.ControlPoint(hill.PadSize)));

    private static IEnumerable<StatedRect> Goals(MapIntent intent)
    {
        foreach (var goal in (intent.Destroyables ?? []).Where(goal => IntentCheck.Authored(goal.Stamp)))
        {
            var (width, height, depth) = goal.Extent;
            var body = new StatedRect(LayoutRoles.GoalBody, ColumnRect.FromSize(0, 0, width, depth), Name: goal.Id, Foot: goal.Height.OverGround ?? 0, Top: (goal.Height.OverGround ?? 0) + height);
            yield return body;
            if (!goal.Seal) yield return body with { Role = LayoutRoles.MonumentBody };
        }
        foreach (var core in (intent.Cores ?? []).Where(core => IntentCheck.Authored(core.Stamp)))
        {
            if (core.Shape?.LavaBounds is not { } held) continue;
            var lava = new StatedRect(LayoutRoles.CoreLava, ColumnRect.FromSize(0, 0, held.Width, held.Depth), Name: core.Id, Top: held.Height);
            yield return lava;
            yield return lava with { Role = LayoutRoles.GoalBody, Foot = core.Height.OverGround ?? 0, Top = (core.Height.OverGround ?? 0) + held.Height };
        }
    }

    private static IEnumerable<StatedRect> Rooms(MapIntent intent)
    {
        var rooms = intent.Spawns.Where(spawn => IntentCheck.Authored(spawn.Stamp)).Select(spawn => (spawn.Id, spawn.Protection, spawn.House, Point: (Pt?)spawn.Point))
            .Concat((intent.Wools ?? []).Where(wool => IntentCheck.Authored(wool.Stamp)).Select(wool => (wool.Id, wool.Protection, wool.House, Point: (Pt?)null)));
        foreach (var (id, protection, house, point) in rooms)
        {
            foreach (var region in protection.Select(region => region.Bounds))
                yield return new StatedRect(LayoutRoles.RoomRegion, RegionSpan.Blocks(region), Name: id, At: region.Centre);
            if (point is { } at && protection.Count > 0)
                yield return new StatedRect(LayoutRoles.SpawnPlace, ColumnRect.Around([Column.Holding(at.X, at.Z)]), Name: id, At: (at.X, at.Z));
            if (house?.Bounds is { } building) yield return new StatedRect(LayoutRoles.RoomBuilding, RegionSpan.Blocks(building), Name: id);
        }
    }
}
