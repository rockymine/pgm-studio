using PgmStudio.Domain;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export;

/// <summary>Checks of a built world (<see cref="CheckStation.World"/>): what the world the export writes holds,
/// asked of the world and its resolved intent rather than of the documents it was built from.</summary>
public static class WorldChecks
{
    /// <summary>Every wool has, in the built world, a monument for each team that captures it. The build seats a
    /// capturing team's monuments in that team's spawn room, so a team with no spawn room has nowhere to bring
    /// the wool: the room stands and the wool can never be placed.</summary>
    [Check(CheckStation.World)]
    public static IEnumerable<Finding> EveryWoolHasItsMonuments(BuiltWorld built)
    {
        var intent = built.ResolvedIntent;
        foreach (var wool in intent.Wools ?? [])
        {
            var seated = wool.Monuments.Select(monument => monument.Team).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var team in WoolTeams.Capturers(intent, wool).Where(team => !seated.Contains(team)))
                yield return new Finding(ObjectiveRules.WoolCapturers,
                    $"the {wool.Color ?? wool.Owner} wool, which {wool.Owner} defends, has no monument for {team} in "
                    + $"the built world: {team} has no spawn room to seat one in",
                    Severity.Complaint, Subjects: [wool.Owner]);
        }
    }
}
