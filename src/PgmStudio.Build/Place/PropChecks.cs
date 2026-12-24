using PgmStudio.Build.Dressing;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Asks the criteria a prop is held to before a block of it is laid.</summary>
public static class PropChecks
{
    private static readonly string[] LaidWhole = [PieceKinds.Tree, PieceKinds.Cloud, PieceKinds.Chest];

    /// <summary>Why the copies may not stand, or null where they may; what only complains is added to the answers.</summary>
    public static Finding? Declines(BuildSite site, PlacedProp prop, IReadOnlyList<PropSite> seats)
    {
        var (dressing, kind, around) = (site.Dressing, seats[0].Ready.Piece.Id.Kind, site.Around);
        var aloft = prop is IPointPlacement { Course: not null };
        if (kind == PieceKinds.Boulder && !aloft && Lies(dressing, prop, seats[0].Ready.Piece) is { } steep) return steep;

        var remarks = new List<Finding>();
        var whole = LaidWhole.Contains(kind);
        var space = new Space(site.Log, site.World, Regions: dressing.Context.Regions, Surface: aloft ? null : dressing.Context.GroundFor(prop));
        var stopped = Asking.Stops(space, Asked(site, seats, around, at => at.Part == StampParts.Foot, seat => seat.FootUnderWorld), remarks)
            ?? Asking.Loses(site.Log, Asked(site, seats, around, _ => whole), whole ? Kept(site, seats) : [], remarks);
        if (stopped is null) dressing.Answers.AddRange(remarks);
        return stopped;
    }

    private static Finding? Lies(DressingSite site, PlacedProp prop, Piece piece)
    {
        var (context, drawn) = (site.Context, ((IPointPlacement)prop).ToFrame().Origin);
        var stated = new StatedRect(LayoutRoles.BoulderSite, ColumnRect.FromSize(drawn.X, drawn.Z, 1, 1), Name: piece.Id.Unit);
        Finding? Fails(Criterion criterion) => StatedCheck.Declines(criterion, stated, context.GroundFor(prop));
        if (Fails(SlopeCriteria.BoulderOffTheFace) is { } steep) return PropAnswers.TurnsAway(steep, site.Answers, out var decline) ? decline : null;
        if (context.CliffAngleAt?.Invoke(prop.Layer, drawn.X, drawn.Z) is { } cliff
            && Fails(SlopeCriteria.BoulderOffTheCliff with { Limits = [Limit.Most(nameof(SlopeCriteria.ThemeMost), cliff - 1, MeasureUnit.Degrees)] }) is { } painted) site.Answers.Add(painted);
        return null;
    }

    private static List<(Piece Piece, BuildStep Step)> Asked(BuildSite site, IEnumerable<PropSite> seats, MaskSurroundings around, Func<PartBlock, bool> always,
        Func<PropSite, IEnumerable<PartBlock>>? besides = null) =>
    [
        .. seats.GroupBy(seat => seat.Ready.Piece.Id).Select(own => (own.First().Ready.Piece, Commit.Step(site.Log, BuildOperations.Place, own.Key,
            [.. own.SelectMany(seat => seat.Lands(around) is var lands ? Footed(seat).Where(at => always(at) || lands.Contains((at.Block.X, at.Block.Y, at.Block.Z)))
                    .Concat(besides?.Invoke(seat) ?? []) : [])
                .GroupBy(at => at.Part).Select(part => ((string?)part.Key, (IReadOnlyList<LaidBlock>)[.. part.Select(at => at.Block)]))]))),
    ];

    private static IEnumerable<PartBlock> Footed(PropSite seat)
    {
        if (seat.Prop is not RecipeProp || seat.Wanted.Count == 0) return seat.Wanted;
        var lowest = seat.Wanted.Min(at => at.Block.Y);
        return seat.Wanted.Select(at => at.Block.Y == lowest ? at with { Part = StampParts.Foot } : at);
    }

    private static List<BuildStep> Kept(BuildSite site, IEnumerable<PropSite> seats) =>
        [.. seats.SelectMany(seat => seat.Wanted.Zip(seat.Stood(site.World))).Where(at => !at.Second.IsAir).Select(at => at.First.Block).Distinct()
            .GroupBy(block => site.Log.BlockAt(block.X, block.Y, block.Z)?.Piece is { } owner && owner.Kind != PieceKinds.Stroke ? owner : GroundPieces.Rest)
            .Select(owner => Commit.Step(site.Log, BuildOperations.Place, owner.Key, [(null, [.. owner])]))];
}
