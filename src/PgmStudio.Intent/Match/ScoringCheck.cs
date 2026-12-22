using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Intent;

/// <summary>What the score boxes, the control points and the end of the match break, asked of the intent.</summary>
public static class ScoringCheck
{
    /// <summary>Every fault of the pieces a match is scored with, each named once, on the piece its author stated.</summary>
    public static IEnumerable<Finding> Check(MapIntent intent)
    {
        var played = SymmetryExpander.Expand(intent);
        var hills = played.ControlPoints ?? [];
        var stated = hills.Where(hill => hill.Stamp.Image == 0).ToList();
        return [.. Boxes(intent, hills), .. Hills(stated), .. Ending(played, hills)];
    }

    private static IEnumerable<Finding> Boxes(MapIntent intent, IReadOnlyList<ControlPointIntent> hills)
    {
        foreach (var (score, index) in (intent.ScoreBoxes ?? []).Select((score, index) => (score, index)))
        {
            var name = $"score box {index + 1}";
            string[] subjects = [name];
            if (intent.Teams is { Count: > 0 } teams && !teams.Any(team => IntentNaming.TeamId(team.Id) == IntentNaming.TeamId(score.Team)))
                yield return new Finding(ObjectiveRules.ScoreBoxTeam,
                    $"{name} scores for the team '{score.Team}', which is not one of {string.Join(", ", teams.Select(team => team.Id))}",
                    Subjects: subjects);
            if (!score.Box.Size.IsSolid)
            {
                yield return new Finding(ObjectiveRules.ScoreBoxWithoutBlocks,
                    $"{name} is {score.Box.Width} by {score.Box.Height} by {score.Box.Depth} blocks and holds no block", Subjects: subjects);
                continue;
            }
            if (score.Points < 0) yield return Negative(name, score.Points, subjects);
            foreach (var hill in hills.Where(hill => ShapeRelation.Of(Pad(hill), score.Box.Footprint).Overlaps))
                yield return new Finding(ObjectiveRules.ScoreBoxOnPoint, $"{name} stands on {Name(hill)}",
                    Severity.Complaint, Subjects: [name, hill.Id]);
        }
        if (intent.KillPoints < 0) yield return Negative("a kill", intent.KillPoints.Value, ["killPoints"]);
    }

    private static IEnumerable<Finding> Hills(IReadOnlyList<ControlPointIntent> hills)
    {
        foreach (var (hill, index) in hills.Select((hill, index) => (hill, index)))
        {
            if (hill.Points < 0) yield return Negative(Name(hill), hill.Points, [hill.Id]);
            if (hill.Size is < ObjectiveDefaults.MinControlPointSize or > ObjectiveDefaults.MaxControlPointSize)
                yield return new Finding(ObjectiveRules.PointSize,
                    $"{Name(hill)} is stated {hill.Size} blocks wide and built {Side(hill)} blocks wide",
                    Severity.Complaint, Subjects: [hill.Id],
                    Measured: new Measurement(hill.Size, ObjectiveDefaults.MinControlPointSize, ObjectiveDefaults.MaxControlPointSize));
            foreach (var other in hills.Skip(index + 1).Where(other => ShapeRelation.Of(Pad(other), Pad(hill)).Overlaps))
                yield return new Finding(ObjectiveRules.PointsShareGround, $"{Name(hill)} and {Name(other)} overlap",
                    Severity.Complaint, Subjects: [hill.Id, other.Id]);
        }
    }

    private static IEnumerable<Finding> Ending(MapIntent played, IReadOnlyList<ControlPointIntent> hills)
    {
        var end = MatchEnd.Of(played, hills);
        if (MatchEnd.Scores(played) && !end.Ends)
            yield return new Finding(ObjectiveRules.NothingEndsTheMatch,
                "teams score on the map, and it has no score limit, no time limit and no objective that ends the match");
        var rate = MatchEnd.PaidPerSecond(hills);
        if (rate > 0 && end.ScoreLimit is { } limit && limit / rate < ObjectiveDefaults.ShortestControlPointHoldSeconds)
            yield return new Finding(ObjectiveRules.HeldTooSoon,
                $"a team holding every capture point reaches the score limit of {limit} in {limit / rate:0.#} seconds, "
                + $"less than {ObjectiveDefaults.ShortestControlPointHoldSeconds} seconds",
                Severity.Complaint, Measured: new Measurement(limit / rate, Low: ObjectiveDefaults.ShortestControlPointHoldSeconds));
    }

    private static Finding Negative(string payer, double points, IReadOnlyList<string> subjects) =>
        new(ObjectiveRules.NegativePoints, $"{payer} pays {points:0.##} points, less than 0", Severity.Complaint, Subjects: subjects,
            Measured: new Measurement(points, Low: 0));

    private static string Name(ControlPointIntent hill) =>
        hill.Name.Length > 0 ? $"capture point '{hill.Name}'" : $"the capture point at ({hill.Anchor.X:0.#}, {hill.Anchor.Z:0.#})";

    private static int Side(ControlPointIntent hill) =>
        Math.Clamp(hill.Size, ObjectiveDefaults.MinControlPointSize, ObjectiveDefaults.MaxControlPointSize);

    private static ColumnRect Pad(ControlPointIntent hill)
    {
        var (width, depth) = ObjectiveFootprint.ControlPoint(Side(hill));
        var (x, z) = ObjectiveFootprint.AnchorCell(hill.Anchor.X, hill.Anchor.Z);
        return ObjectiveFootprint.Centred(x, z, width, depth);
    }
}
