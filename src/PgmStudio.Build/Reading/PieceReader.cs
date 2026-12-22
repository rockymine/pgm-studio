using PgmStudio.Intent;

namespace PgmStudio.Build.Reading;

/// <summary>Reads a map's documents into the list of pieces the builder runs.</summary>
public static class PieceReader
{
    /// <summary>The map with its team images made, its pieces named and listed in build order.</summary>
    public static ReadMap Read(MapIntent intent, BuildOptions options)
    {
        var map = new ReadMap(PieceNames.Assign(SymmetryExpander.Expand(intent)), options);
        return map with { Pieces = [.. ReaderTable.Rows.SelectMany(row => row.Pieces(map)).Select(RecipeCatalogue.Checked)] };
    }
}
