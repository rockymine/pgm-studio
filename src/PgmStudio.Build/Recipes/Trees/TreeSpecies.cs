namespace PgmStudio.Build.Recipes.Trees;

/// <summary>What a tree is made of: its log block and its leaf block.</summary>
public sealed record TreeWood(string Name, int LogId, int LogData, int LeafId, int LeafData);

/// <summary>A vanilla tree species: its wood, its crown and its proportions, the height that of trunk and crown.</summary>
public sealed record TreeSpecies(
    string Name,
    TreeWood Wood,
    CanopyProfile Profile,
    double Height,
    double CanopyRadius,
    double Lean = 0,
    bool WideTrunk = false)
{
    /// <summary>This species' proportions at <paramref name="height"/> blocks tall, crown and lean scaled with it and the trunk what is left.</summary>
    public TemplateShape ShapeAt(double height)
    {
        var wanted = Math.Clamp(height, 4, 60);
        var radius = CanopyRadius * (wanted / Height);
        var trunk = Math.Max(1, wanted - CanopyProfiles.Rise(Profile, radius));
        return new TemplateShape(trunk, radius, Profile, Lean * (wanted / Height), WideTrunk);
    }
}
