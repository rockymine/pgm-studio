using PgmStudio.Vocabulary;
using PgmStudio.Geom;
namespace PgmStudio.Build.Composition.Boards;

/// <summary>A goal and the ground it covers, in the units the placement rule compares — the footprint the
/// stamper will build, never the marker it is anchored on. <see cref="On"/> names what it stands on when the
/// caller knows (a plan piece), and is absent when the goal is read back off a built world.</summary>
public readonly record struct PlacedGoal(string Kind, string Id, ColumnRect Footprint, string? On = null);

/// <summary>The check that every monument and core stands on land.</summary>
public static class ObjectivePlacement
{
    /// <summary>A refusal for each of <paramref name="goals"/> whose footprint reaches off <paramref name="land"/>.</summary>
    public static Findings Check(IEnumerable<PlacedGoal> goals, Columns land)
    {
        var findings = new List<Finding>();

        foreach (var goal in goals)
        {
            var where = goal.On is { } on ? $" on piece '{on}'" : "";
            var size = $"{goal.Footprint.Width} by {goal.Footprint.Depth} blocks";

            if (!Columns.Of(goal.Footprint).Except(land).IsEmpty)
                findings.Add(Misplaced(ObjectiveRules.Placement,
                    $"{goal.Kind} '{goal.Id}'{where} is {size} and has void under part of it",
                    goal.Id, goal.On));
        }

        return findings;
    }

    /// <summary>The finding names the marker's own id ahead of the ground it stands on: a refusal that named
    /// only the piece is ambiguous the moment two goals share one, and the id is what makes the answer
    /// actionable to a caller that must then move one specific marker.</summary>
    private static Finding Misplaced(string rule, string message, params string?[] subjects) =>
        new(rule, message, Subjects: [.. subjects.OfType<string>()]);
}
