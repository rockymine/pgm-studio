using PgmStudio.Measures;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>Notes the props that stand at one point: trees, boulders, chests, clouds and every stated recipe.</summary>
public static class PropOperations
{
    /// <summary>Counts a prop and its copies, and notes the blocks that did not land.</summary>
    public static void Noted(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        if (copies[0].Settings is not PlacedProp prop) return;
        var (dressing, id) = (site.Dressing, copies[0].Id);
        var laid = ready.Select(piece => Landed(site, new PropSite(prop, piece))).ToList();
        dressing.Count(id.Kind, ready.Count);
        if (!StandsWhole(id) && PropLanding.Cut(id, laid) is { } cut) dressing.Answers.Add(cut);
        if (prop is RecipeProp { Style: var stated }) Credit(stated.Label == PieceKinds.Tree ? dressing.TreeBuilders : dressing.ObjectBuilders, stated.Builder);
    }

    private static bool StandsWhole(PieceId piece) => piece.Kind is PieceKinds.Boulder or PieceKinds.House;

    private static PropLanding Landed(BuildSite site, PropSite seat)
    {
        var (dressing, piece) = (site.Dressing, seat.Ready.Piece);
        List<BlockPlace> wanted = [.. seat.Wanted.Select(at => new BlockPlace(at.Block.X, at.Block.Y, at.Block.Z))];
        var landing = new PropLanding(site.World, wanted, seat.Wanted.Zip(seat.Stood(site.World)).Where(at => Holds(at.First.Block, at.Second)).Select(at => at.Second.At).ToHashSet());
        if (landing.Landed.Count > 0) dressing.Raise(piece);
        if (StandsWhole(piece.Id)) dressing.Stamps.Add(new StatedPiece(piece.Id, [.. seat.Wanted.Select(at => at.Block)]));
        else dressing.Clips.AddRange(seat.Wanted.Zip(seat.Stood(site.World)).Where(at => !landing.Landed.Contains(at.Second.At))
            .Select(at => new PropClip(piece.Id, at.Second.At.X, at.Second.At.Y, at.Second.At.Z, at.First.Block.Id, at.Second.Id)));
        return landing;

        bool Holds(LaidBlock own, BlockRead stood) => site.Log.BlockAt(own.X, own.Y, own.Z)?.Piece is { } holder
            && (holder == piece.Id || (holder.At(0) == piece.Id.At(0) && (stood.Id, stood.Data) == (own.Id, own.Data)));
    }

    private static void Credit(List<string> builders, string? builder)
    {
        if (builder?.Trim() is { Length: > 0 } named && !builders.Contains(named, StringComparer.OrdinalIgnoreCase)) builders.Add(named);
    }
}
