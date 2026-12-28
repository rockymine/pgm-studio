using PgmStudio.Measures;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>Notes the pieces that stand at one point: trees, boulders, chests, clouds and every stated recipe.</summary>
public static class PieceOperations
{
    /// <summary>Counts a piece and its copies, and notes the blocks that did not land.</summary>
    public static void Noted(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        if (copies[0].Settings is not PlacedPiece placement) return;
        var (placed, id) = (site.Placed, copies[0].Id);
        var laid = ready.Select(piece => Landed(site, new PieceSite(placement, piece))).ToList();
        placed.Count(id.Kind, ready.Count);
        if (!StandsWhole(id) && PieceLanding.Cut(id, laid) is { } cut) placed.Answers.Add(cut);
        if (placement is RecipedPiece { Blocks: { } blocks } built) Credit(built.StatedKind == PieceKinds.Tree ? placed.TreeBuilders : placed.ObjectBuilders, blocks.Builder);
    }

    private static bool StandsWhole(PieceId piece) => piece.Kind is PieceKinds.Boulder or PieceKinds.House or PieceKinds.Object;

    private static PieceLanding Landed(BuildSite site, PieceSite seat)
    {
        var (placed, piece) = (site.Placed, seat.Ready.Piece);
        List<BlockPlace> wanted = [.. seat.Wanted.Select(at => new BlockPlace(at.Block.X, at.Block.Y, at.Block.Z))];
        var landing = new PieceLanding(site.World, wanted, seat.Wanted.Zip(seat.Stood(site.World)).Where(at => Holds(at.First.Block, at.Second)).Select(at => at.Second.At).ToHashSet());
        if (landing.Landed.Count > 0) placed.Raise(piece);
        if (StandsWhole(piece.Id)) placed.Stamps.Add(new StatedPiece(piece.Id, [.. seat.Wanted.Select(at => at.Block)], piece.Id.Kind == PieceKinds.Object ? [PieceKinds.Observer] : null));
        else placed.Clips.AddRange(seat.Wanted.Zip(seat.Stood(site.World)).Where(at => !landing.Landed.Contains(at.Second.At))
            .Select(at => new PieceClip(piece.Id, at.Second.At.X, at.Second.At.Y, at.Second.At.Z, at.First.Block.Id, at.Second.Id)));
        return landing;

        bool Holds(LaidBlock own, BlockRead stood) => site.Log.BlockAt(own.X, own.Y, own.Z)?.Piece is { } holder
            && (holder == piece.Id || (holder.At(0) == piece.Id.At(0) && (stood.Id, stood.Data) == (own.Id, own.Data)));
    }

    private static void Credit(List<string> builders, string? builder)
    {
        if (builder?.Trim() is { Length: > 0 } named && !builders.Contains(named, StringComparer.OrdinalIgnoreCase)) builders.Add(named);
    }
}
