using PgmStudio.Build.Dressing;
using PgmStudio.Build.Houses;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.PropAnswers;

namespace PgmStudio.Build;

/// <summary>Places buildings: reads the site of every copy, digs it level and lays the recipe.</summary>
public static class HouseOperations
{
    /// <summary>Places a building and its copies, or none and an answer.</summary>
    public static void House(BuildSite site, PropCopies<HouseProp> copies)
    {
        var (dressing, house) = (site.Dressing, copies.Prop);
        if (!Builds(dressing, house)) return;
        dressing.Answers.AddRange(house.Check().Select(finding => finding with { Message = $"{HouseSite.Word} '{house.Id}': {finding.Message}", Subjects = [house.Id] }));
        var claims = dressing.Claims(copies);
        var seats = copies.Pieces.Select(piece => HouseSite.Of(dressing.Context, piece)!).ToList();
        if ((seats.Select(seat => seat.Declines(dressing.Context, claims, dressing.Answers)).FirstOrDefault(decline => decline is not null)
            ?? Closes(dressing, house, seats)) is { } declined)
        {
            dressing.Answers.Add(declined);
            return;
        }

        var dug = seats.Select(seat => Raise(site, seat)).ToList();
        dressing.Count(PieceKinds.House, seats.Count);
        if (dug.MaxBy(digging => digging.Deepest) is { Complaint: { } deep }) dressing.Answers.Add(deep);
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
        foreach (var footprint in seats.Select(seat => seat.Covered.Select(cell => (cell.X, cell.Z)).ToHashSet()))
            foreach (var (road, paving) in site.Roads)
                if (RouteCrossing.Crosses(paving, footprint)
                    && TurnsAway(Declined(DressingRules.RouteCrossed, house.Id, HouseSite.Word,
                        $"overlaps road '{road}' and leaves it in more separate runs than before"), site.Answers, out var crossed))
                    return crossed;
        return site.Ways is { HasRoutes: true } ways
            && ways.Admit(house.Id, [.. seats.SelectMany(seat => seat.Covered).Distinct().Select(cell => (cell.X, cell.Z))]) is { } closed
            && TurnsAway(closed, site.Answers, out _) ? closed : null;
    }

    private static SiteDig Raise(BuildSite site, HouseSite seat)
    {
        var (dressing, dig, house) = (site.Dressing, seat.Digs(site.World), seat.Piece.Id);
        if (dig.Cleared.Count > 0)
            Commit.Write(site.World, site.Log, BuildOperations.Change, house, [(null, [.. dig.Cleared.Select(place => new LaidBlock(place.X, place.Y, place.Z, Blocks.Air, 0))])]);
        site.Lay(seat.Piece);
        dressing.Stamps.Add(new PropStamp(house, [.. BlockRead.Among(site.World, site.Log.BlocksOf(house)
            .SelectMany(column => column.Value.Courses().Select(y => (column.Key.X, y, column.Key.Z))), _ => true)
            .Select(block => new LaidBlock(block.At.X, block.At.Y, block.At.Z, block.Id, block.Data))]));
        dressing.Raise(seat.Piece, listed: false);
        return dig;
    }
}
