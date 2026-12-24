namespace PgmStudio.Intent;

/// <summary>The build ceiling measured over the mean ground, played where none is stated, and the height of the goal markers.</summary>
public static class BuildCeiling
{
    /// <summary>Blocks of build clearance over the terrain's mean surface (<c>G6</c>).</summary>
    public const int OverGround = 20;

    /// <summary>Blocks between a goal marker's floor and the higher of the stated and the measured ceiling.</summary>
    public const int MarkerOver = 5;

    /// <summary>The surface a ceiling is measured from: the mean top of the terrain columns, rounded to the
    /// nearest block. A board with no terrain at all answers 0.</summary>
    public static int Surface(IEnumerable<int> terrainTops)
    {
        long total = 0;
        var columns = 0;
        foreach (var top in terrainTops) { total += top; columns++; }
        return columns == 0 ? 0 : (int)Math.Round((double)total / columns, MidpointRounding.AwayFromZero);
    }

    /// <summary>The ceiling for a map whose terrain surface averages <paramref name="surface"/>.</summary>
    public static int Of(int surface) => surface + OverGround;
}
