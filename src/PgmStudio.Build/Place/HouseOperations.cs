using PgmStudio.Build.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.PropAnswers;

namespace PgmStudio.Build;

/// <summary>Notes buildings.</summary>
public static class HouseOperations
{
    /// <summary>Counts a building and its copies.</summary>
    public static void Noted(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        if (copies[0].Settings is not HouseProp house) return;
        var dressing = site.Dressing;
        foreach (var (piece, built) in copies.Zip(ready))
        {
            dressing.Stamps.Add(new StatedPiece(piece.Id, Stated(new PropSite(house, built))));
            dressing.Raise(piece, listed: false);
        }
        dressing.Count(PieceKinds.House, copies.Count);
    }

    private static IReadOnlyList<LaidBlock> Stated(PropSite copy) =>
        [.. copy.Wanted.Select(at => at.Block).GroupBy(block => (block.X, block.Y, block.Z)).Select(same => same.Last()).Where(block => block.Id != Blocks.Air)];
}
