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
    /// <summary><b><c>OB17</c>, <c>OB24</c>, <c>OB30</c>, <c>OB31</c> — every objective stands on the ground the build laid</b>,
    /// as <see cref="MapExportComposer.CheckGoalPlacement"/> answers it. First, because nothing after it means
    /// anything about a goal over the void.</summary>
    [Check(CheckStation.World, Gate = "objective placement", Order = 0)]
    public static IEnumerable<Finding> ObjectivesStandOnGround(BuiltWorld built) =>
        built.Columns is { } columns ? MapExportComposer.CheckGoalPlacement(columns, built.ResolvedIntent, built.Shells) : Findings.None;

    /// <summary><b><c>OB37</c>, <c>OB38</c> — every monument and core floats over the world as built</b>, as
    /// <see cref="MapExportComposer.CheckGoalsFloat"/> answers it.</summary>
    [Check(CheckStation.World, Gate = "objectives do not float", Order = 1)]
    public static IEnumerable<Finding> ObjectivesFloat(BuiltWorld built) =>
        MapExportComposer.CheckGoalsFloat(built.World, built.ResolvedIntent);

    [Check(CheckStation.World, Gate = "the built world fails a check", Order = 2)]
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
