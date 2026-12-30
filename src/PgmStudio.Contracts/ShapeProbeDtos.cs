using PgmStudio.Vocabulary;

namespace PgmStudio.Contracts;

/// <summary>What one form laid in a box came out as: a picture, or the findings that refuse it.</summary>
/// <param name="Svg">The form drawn, ready to inject, or absent where it is refused.</param>
/// <param name="Findings">Why it is refused, the least size as the lower edge.</param>
/// <param name="LandCells">How many cells of ground it has.</param>
/// <param name="Parts">The part each of its pieces plays, the room last.</param>
public sealed record ShapeProbeResult(string? Svg, IReadOnlyList<Finding> Findings, int LandCells, IReadOnlyList<string> Parts);

/// <summary>The knob surface the probe panel drives, and what each family admits — served rather than
/// restated in the client, so a family gaining a knob does not need a matching edit in the page.</summary>
/// <param name="Families">Every family the probe can ask for, with what each admits.</param>
/// <param name="Mouths">Which side a fill may enter through.</param>
/// <param name="MinLaneWidth">The narrowest corridor width the probe accepts.</param>
/// <param name="MaxLaneWidth">The widest.</param>
public sealed record ShapeProbeSchema(
    IReadOnlyList<ShapeFamilyDto> Families,
    IReadOnlyList<string> Mouths,
    int MinLaneWidth,
    int MaxLaneWidth);

/// <summary>One family's probe surface: its token, minimum box, optional knobs and production admission.</summary>
/// <param name="Token">What the probe names the family by.</param>
/// <param name="Label">The family as an author reads it.</param>
/// <param name="MinW">Minimum box width at default corridor width, in dock frame.</param>
/// <param name="MinH">The minimum box depth, likewise; side mouths swap both.</param>
/// <param name="OnProductionMenu">Whether a composed map can draw it.</param>
/// <param name="Knobs">The optional knobs it accepts.</param>
public sealed record ShapeFamilyDto(
    string Token,
    string Label,
    int MinW,
    int MinH,
    bool OnProductionMenu,
    IReadOnlyList<string> Knobs);
