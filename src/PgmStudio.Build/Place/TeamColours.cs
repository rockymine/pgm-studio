using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Place;

/// <summary>The wool colours the teams of a map build in.</summary>
public static class TeamColours
{
    private const string NoTeam = "white";

    /// <summary>The colour name of a wool: its own, else its owner's, else white.</summary>
    public static string SlugOf(WoolIntent wool, IReadOnlyList<TeamDef>? teams) =>
        WoolColors.Nearest(string.IsNullOrWhiteSpace(wool.Color) ? SlugOf(wool.Owner, teams) : wool.Color);

    /// <summary>The wool damage value of <paramref name="team"/>, white for a team the map has not.</summary>
    public static int DamageOf(string team, IReadOnlyList<TeamDef>? teams) => WoolColors.DamageOf(SlugOf(team, teams));

    /// <summary>The colour name of <paramref name="team"/>, white for a team the map has not.</summary>
    public static string SlugOf(string team, IReadOnlyList<TeamDef>? teams) => teams?.FirstOrDefault(known => known.Id == team)?.Color ?? NoTeam;

    /// <summary>The kind of block <paramref name="id"/> in a colour, white for a colour no dye is near.</summary>
    public static BlockState Dyed(int id, string colour) =>
        Blocks.Named($"{WoolColors.Label(WoolColors.All[WoolColors.DamageOf(colour)])} {Blocks.Name(id, -1)}") is { } dyed ? new(dyed.Id, dyed.Data)
            : throw new ArgumentException($"block {id} takes no dye", nameof(id));
}
