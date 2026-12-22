namespace PgmStudio.Contracts;

/// <summary>One numbered picture of a debug mosaic: a map, the debug board's query words for it and its caption.</summary>
/// <param name="Map">The map's slug.</param>
/// <param name="Query">The words `render/debug` takes, as a query string without its `?`.</param>
/// <param name="Caption">The line written above the picture.</param>
public sealed record DebugTileRequest(string Map, string Query = "", string Caption = "");

/// <summary>Many debug boards drawn into one numbered picture, in the order given.</summary>
/// <param name="Tiles">The pictures, at most 48.</param>
/// <param name="Columns">Pictures in a row, 1 to 12.</param>
/// <param name="TileWidth">Pixels each picture is drawn across, 120 to 1200.</param>
/// <param name="Title">The line above the whole sheet.</param>
/// <param name="Footnote">The line under its legend.</param>
/// <param name="Format">`svg` or `png`.</param>
public sealed record DebugMosaicRequest(IReadOnlyList<DebugTileRequest> Tiles, int Columns = 4, int TileWidth = 380,
    string Title = "", string Footnote = "", string Format = DebugMosaicFormats.Svg);

/// <summary>What a debug mosaic is answered as.</summary>
public static class DebugMosaicFormats
{
    public const string Svg = "svg", Png = "png";
}
