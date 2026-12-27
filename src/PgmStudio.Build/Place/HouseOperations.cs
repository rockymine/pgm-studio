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

/// <summary>Asks and notes buildings.</summary>
public static class HouseOperations
{
    /// <summary>Whether a building and its copies may stand.</summary>
    public static bool Stands(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        if (copies[0].Settings is not HouseProp house) return true;
        var dressing = site.Dressing;
        if (!Builds(dressing, house)) return false;
        dressing.Answers.AddRange(house.Check().Select(finding => finding with { Message = $"{HouseSite.Word} '{house.Id}': {finding.Message}", Subjects = [house.Id] }));
        var seats = copies.Select(piece => HouseSite.Of(dressing.Context, piece)!).ToList();
        if ((PropChecks.Declines(site, seats, ready, dressing.Answers)
            ?? seats.Select(seat => seat.Declines(dressing.Answers)).FirstOrDefault(decline => decline is not null)
            ?? Closes(dressing, house, seats)) is { } declined)
        {
            dressing.Answers.Add(declined);
            return false;
        }
        if (seats.Select(seat => seat.Digs(site.World)).MaxBy(digging => digging.Deepest) is { Complaint: { } deep }) dressing.Answers.Add(deep);
        return true;
    }

    /// <summary>Counts a building and its copies.</summary>
    public static void Noted(BuildSite site, IReadOnlyList<Piece> copies, IReadOnlyList<ReadyPiece> ready)
    {
        if (copies[0].Settings is not HouseProp) return;
        var dressing = site.Dressing;
        foreach (var piece in copies)
        {
            dressing.Stamps.Add(new StatedPiece(piece.Id, [.. BlockRead.Among(site.World, site.Log.BlocksOf(piece.Id)
                .SelectMany(column => column.Value.Courses().Select(y => new BlockPlace(column.Key.X, y, column.Key.Z))), _ => true)
                .Select(block => new LaidBlock(block.At.X, block.At.Y, block.At.Z, block.Id, block.Data))]));
            dressing.Raise(piece, listed: false);
        }
        dressing.Count(PieceKinds.House, copies.Count);
    }

    private static bool Builds(DressingSite site, HouseProp house)
    {
        if (house.Plan() is not { } plan)
        {
            site.Answers.AddRange(house.Check().Refusals.Select(refusal =>
                refusal with
                {
                    Message = $"{HouseSite.Word} '{house.Id}' makes no building: {refusal.Message}", Severity = Severity.Decline, Field = null, Subjects = [house.Id],
                }));
            return false;
        }
        if (StatedCheck.Declines(SizeCriteria.HouseWideEnough, new StatedRect(LayoutRoles.HousePlan, plan.Bounds, Name: house.Id)) is not { } narrow) return true;
        site.Answers.Add(narrow);
        return false;
    }

    private static Finding? Closes(DressingSite site, HouseProp house, List<HouseSite> seats)
    {
        foreach (var footprint in seats.Select(seat => seat.Covered.ToHashSet()))
            foreach (var (road, paving) in site.Roads)
                if (RouteCrossing.Crosses(paving, footprint)
                    && TurnsAway(Declined(DressingRules.RouteCrossed, house.Id, HouseSite.Word,
                        $"overlaps road '{road}' and leaves it in more separate runs than before"), site.Answers, out var crossed))
                    return crossed;
        return site.Ways is { HasRoutes: true } ways
            && ways.Admit(house.Id, [.. seats.SelectMany(seat => seat.Covered).Distinct()]) is { } closed
            && TurnsAway(closed, site.Answers, out _) ? closed : null;
    }
}
