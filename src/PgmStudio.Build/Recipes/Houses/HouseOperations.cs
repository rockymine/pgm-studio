using PgmStudio.Build.Place;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.PropAnswers;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>Notes and paints buildings.</summary>
public static class HouseOperations
{
    /// <summary>Counts a building and its copies, and paints a house with its style's rules.</summary>
    public static void Noted(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        if (copies[0].Settings is not HouseProp house)
        {
            PaintByStyle(site, ready);
            return;
        }
        var dressing = site.Dressing;
        foreach (var (piece, built) in copies.Zip(ready))
        {
            dressing.Stamps.Add(new StatedPiece(piece.Id, Stated(new PropSite(house, built))));
            dressing.Raise(piece, listed: false);
        }
        dressing.Count(PieceKinds.House, copies.Count);
        PaintByStyle(site, ready);
    }

    private static void PaintByStyle(BuildSite site, IReadOnlyList<ReadyPiece> ready)
    {
        foreach (var built in ready)
            if (built.Settings is HouseSettings { House: { } stated })
                PiecePaint.Restate(site, built.Piece.Id, PiecePaint.LayStyle(site.World, site.Log, site.Around, built.Piece, stated));
    }

    private static IReadOnlyList<LaidBlock> Stated(PropSite copy) =>
        [.. copy.Wanted.Select(at => at.Block).GroupBy(block => (block.X, block.Y, block.Z)).Select(same => same.Last()).Where(block => block.Id != Blocks.Air)];
}
