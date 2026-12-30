namespace PgmStudio.Contracts;

/// <summary>What each theme of a map covers, is made of and meets.</summary>
/// <param name="Themes">How many distinct themes the map's ground carries.</param>
/// <param name="Palette">The count of distinct <c>id:data</c> surface blocks over every theme.</param>
/// <param name="ByTheme">One row per theme, largest first.</param>
/// <param name="Adjacency">Every pair of themes with a seam, largest first.</param>
public sealed record ThemeCensusResultDto(
    int Themes, int Palette, IReadOnlyList<ThemeCensusDto> ByTheme, IReadOnlyList<ThemeSeamDto> Adjacency);

/// <summary>One theme's share of a map: a registered theme id, or the map default.</summary>
/// <param name="Id">The theme id.</param>
/// <param name="Cells">How many ground cells it paints.</param>
/// <param name="Share">That, over the map's ground cells, 0 to 1.</param>
/// <param name="Materials">Surface blocks as <c>id:data name</c>, most frequent first, at most twelve.</param>
/// <param name="MaterialCount">Distinct surface blocks, counted before the cut.</param>
public sealed record ThemeCensusDto(
    string Id, int Cells, double Share, IReadOnlyList<string> Materials, int MaterialCount);

/// <summary>Two themes with a seam.</summary>
/// <param name="A">One theme, ordered before <paramref name="B"/> so a pair is named once.</param>
/// <param name="B">The other.</param>
/// <param name="Cells">How many 4-neighbour cell pairs cross from one to the other.</param>
public sealed record ThemeSeamDto(string A, string B, int Cells);
