namespace PgmStudio.Contracts;

/// <summary>One numbered picture of a debug mosaic: a map, the query words of its picture and its caption.</summary>
/// <param name="Map">The map's slug.</param>
/// <param name="Query">The words of `render/debug` or `render/eye`, without the `?`.</param>
/// <param name="Caption">The line written above the picture.</param>
/// <param name="Picture">`debug` or `eye`.</param>
public sealed record DebugTileRequest(string Map, string Query = "", string Caption = "", string Picture = DebugTilePictures.Debug);

/// <summary>What a tile of a debug mosaic draws.</summary>
public static class DebugTilePictures
{
    public const string Debug = "debug", Eye = "eye";
}

/// <summary>Many debug boards drawn into one numbered picture, in the order given.</summary>
/// <param name="Tiles">At most 48 pictures, 12 of them eye scenes.</param>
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
