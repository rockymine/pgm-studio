using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Criteria;

/// <summary>One build zone criterion judged at one place: a zone piece, or the middle zone against the front.</summary>
/// <param name="Criterion">The criterion's name.</param>
/// <param name="At">The column it was judged at.</param>
/// <param name="Met">Whether the zone meets it there.</param>
/// <param name="Says">What was measured, in words.</param>
public sealed record ZoneJudgement(string Criterion, (int X, int Z) At, bool Met, string Says);

/// <summary>The criteria a build zone is judged by over the built world and what the intent states.</summary>
public static class BuildZoneCriteria
{
    /// <summary>A zone piece lies over void somewhere: a zone wholly over ground lets nothing be built.</summary>
    public const string ZoneOverVoid = "zoneOverVoid";

    /// <summary>Two zone pieces never meet at a corner alone, which leaves no face to place a block against.</summary>
    public const string ZonesShareAFace = "zonesShareAFace";

    /// <summary>Each end of the middle zone reaches the front's end, or lines up with a mid island's edge.</summary>
    public const string ZoneClosesFront = "zoneClosesFront";

    /// <summary>Coasts facing each other over the front's rows have a zone across the void between them.</summary>
    public const string CrossingHasZone = "crossingHasZone";

    /// <summary>Every build zone criterion.</summary>
    public static readonly IReadOnlyList<string> All = [ZoneOverVoid, ZonesShareAFace, ZoneClosesFront, CrossingHasZone];

    /// <summary>Every build zone criterion judged on <paramref name="world"/>, with the front they read; nothing unless players build over void.</summary>
    public static (IReadOnlyList<ZoneJudgement> Judgements, ZoneFront.Reading? Front) Judge(VoxelWorld world, ZoneStatements statements)
    {
        var judgements = new List<ZoneJudgement>();
        if (!statements.OverVoid) return (judgements, null);
        var pieces = GridComponents.Label(statements.Zone);
        foreach (var piece in pieces)
        {
            var overVoid = piece.Count(cell => world.GetBlock(cell.X, 0, cell.Z).Id == Blocks.Air);
            judgements.Add(new ZoneJudgement(ZoneOverVoid, piece[0], overVoid > 0,
                $"{overVoid} of {piece.Count} columns over void"));
        }
        for (var first = 0; first < pieces.Count; first++)
            for (var second = first + 1; second < pieces.Count; second++)
                if (ShapeRelation.Of(Columns.Of(pieces[first]), Columns.Of(pieces[second])).Contact == ShapeContact.Corner)
                    judgements.Add(new ZoneJudgement(ZonesShareAFace, pieces[first][0], false,
                        $"meets the piece at {pieces[second][0].X},{pieces[second][0].Z} at a corner only"));

        var front = Extent.Front(world, statements.Zone, statements.First, statements.Second);
        if (front is { Diagonal: true }) return (judgements, front);
        if (front is { Joined: true })
            judgements.Add(new ZoneJudgement(ZoneClosesFront, front.At(front.Zone.Min), true, "the halves are joined by ground"));
        if (front is { Joined: false })
        {
            judgements.Add(Closes(front));
            var offered = front.Crossings.Where(crossing => crossing.Rows.Max - crossing.Rows.Min >= BuildZoneFit.CrossingRows).ToList();
            judgements.Add(offered.Count == 0
                ? new ZoneJudgement(CrossingHasZone, front.At(front.Zone.Min), true, "no coasts face each other across open void")
                : new ZoneJudgement(CrossingHasZone, front.At(offered[0].Rows.Min), false, string.Join("; ", offered.Select(crossing =>
                    $"{crossing.Rows.Max - crossing.Rows.Min} rows at {front.Axis} {crossing.Rows.Min} to {crossing.Rows.Max - 1} face across {crossing.Gap} blocks"))));
        }
        return (judgements, front);
    }

    private static ZoneJudgement Closes(ZoneFront.Reading front)
    {
        var allowed = BuildZoneFit.EndAllowance(front);
        bool OnIsland(int end) => end <= BuildZoneFit.IslandSlack && end >= -BuildZoneFit.IslandSlack;
        var lowShort = front.Ends.Low > allowed && !(front.IslandEnds is { } low && OnIsland(low.Low));
        var highShort = front.Ends.High > allowed && !(front.IslandEnds is { } high && OnIsland(high.High));
        var says = $"zone {front.Axis} {front.Zone.Min} to {front.Zone.Max - 1} on a front {front.Front.Min} to {front.Front.Max - 1}, "
                   + $"ends inset {front.Ends.Low} and {front.Ends.High}"
                   + (front.Island is { } island ? $", mid island {island.Min} to {island.Max - 1}" : "");
        return new ZoneJudgement(ZoneClosesFront, front.At(lowShort || !highShort ? front.Zone.Min : front.Zone.Max - 1),
            !lowShort && !highShort, says);
    }
}
