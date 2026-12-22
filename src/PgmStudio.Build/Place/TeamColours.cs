using PgmStudio.Intent;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build;

/// <summary>The wool colours the teams of a map build in.</summary>
public static class TeamColours
{
    private const string NoTeam = "white";

    /// <summary>The colour name of a wool: its own, else its owner's, else white.</summary>
    public static string SlugOf(WoolIntent wool, IReadOnlyList<TeamDef>? teams) =>
        WoolColors.Nearest(string.IsNullOrWhiteSpace(wool.Color) ? Of(wool.Owner, teams) : wool.Color);

    /// <summary>The wool damage value of <paramref name="team"/>, white for a team the map has not.</summary>
    public static int DamageOf(string team, IReadOnlyList<TeamDef>? teams) => WoolColors.DamageOf(Of(team, teams));

    private static string Of(string team, IReadOnlyList<TeamDef>? teams) => teams?.FirstOrDefault(known => known.Id == team)?.Color ?? NoTeam;
}
