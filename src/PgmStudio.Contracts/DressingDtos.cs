namespace PgmStudio.Contracts;

/// <summary>One option a piece's picker offers, as a card.</summary>
/// <param name="Key">What a piece names the option by.</param>
/// <param name="Label">The option as an author reads it.</param>
/// <param name="Svg">The card picture, drawn by the algorithm the export runs.</param>
/// <param name="Defaults">The other settings the option brings, as a JSON patch.</param>
public sealed record PieceOptionDto(string Key, string Label, string Svg, string? Defaults = null);
