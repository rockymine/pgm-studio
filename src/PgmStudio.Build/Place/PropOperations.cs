using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Places the props that stand at one point: trees, boulders, chests, schematics and clouds.</summary>
public static class PropOperations
{
    /// <summary>Lays a prop and its copies, or none and an answer.</summary>
    public static void Lay<T>(BuildSite site, PropCopies<T> copies) where T : PlacedProp
    {
        var (dressing, prop) = (site.Dressing, copies.Prop);
        var seats = copies.Pieces.Select(piece => site.Read(piece) is { } ready ? new PropSite(prop, Owned(copies, ready)) : null).OfType<PropSite>().ToList();
        if (seats.All(seat => seat.Wanted.Count == 0)) return;
        if (PropChecks.Declines(site, prop, seats) is { } declined)
        {
            dressing.Answers.Add(declined);
            return;
        }

        var laid = seats.Select(seat => Laid(site, seat)).ToList();
        dressing.Count(copies.Id.Kind, seats.Count);
        if (prop is not BoulderProp && PropLanding.Cut(copies.Id, laid) is { } cut) dressing.Answers.Add(cut);
        if (prop is SchematicProp schematic) Credit(dressing.SchematicBuilders, schematic.Style.Builder);
        if (prop is TreeProp { Style: { Form: TreeForm.Copied } copied }) Credit(dressing.TreeBuilders, copied.Builder);
    }

    private static ReadyPiece Owned<T>(PropCopies<T> copies, ReadyPiece ready) where T : PlacedProp => copies.Prop is not TreeProp ? ready
        : ready with { Piece = ready.Piece with { Id = copies.Pieces.First(first => first.Placement.Frame.Origin == ready.Piece.Placement.Frame.Origin).Id } };

    private static PropLanding Laid(BuildSite site, PropSite seat)
    {
        var (dressing, piece) = (site.Dressing, seat.Ready.Piece);
        var stood = seat.Stood(site.World);
        site.Place(seat.Ready);
        var landing = new PropLanding(site.World, [.. seat.Wanted.Select(at => new BlockPlace(at.Block.X, at.Block.Y, at.Block.Z))],
            seat.Wanted.Zip(stood).Where(at => seat.Lands(at.First, at.Second, site.Held) && site.Log.BlockAt(at.Second.At.X, at.Second.At.Y, at.Second.At.Z)?.Piece == piece.Id)
                .Select(at => at.Second.At).ToHashSet());
        if (landing.Landed.Count > 0) dressing.Raise(piece);
        if (seat.Prop is BoulderProp) dressing.Stamps.Add(new PropStamp(piece.Id, [.. seat.Wanted.Select(at => at.Block)]));
        else dressing.Clips.AddRange(seat.Wanted.Zip(stood).Where(at => !landing.Landed.Contains(at.Second.At))
            .Select(at => new PropClip(piece.Id, at.Second.At.X, at.Second.At.Y, at.Second.At.Z, at.First.Block.Id, at.Second.Id)));
        return landing;
    }

    private static void Credit(List<string> builders, string? builder)
    {
        if (builder?.Trim() is { Length: > 0 } named && !builders.Contains(named, StringComparer.OrdinalIgnoreCase)) builders.Add(named);
    }
}
