using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Composition;

/// <summary>What a plan derives from its player count alone, before a piece is placed.</summary>
/// <param name="Symmetry">The symmetry the board is folded by.</param>
/// <param name="Teams">2 or 4.</param>
/// <param name="PlayersPerTeam">The players of a team, brought into the size ladder.</param>
/// <param name="Band">The <see cref="SizeBands"/> word the player count falls in.</param>
/// <param name="Cell">Blocks per proxy cell.</param>
/// <param name="Surface">Base island surface height.</param>
/// <param name="LaneWidth">The width of a lane, in cells.</param>
/// <param name="WoolLaneWidth">The width of the lane to a wool, in cells.</param>
/// <param name="BoardWidthBlocks">The whole board's extent across the direction the symmetry doubles, in blocks.</param>
/// <param name="BoardLengthBlocks">The whole board's extent along that direction, in blocks.</param>
/// <param name="LandPerTeam">The land the grower spends on a team, in square blocks.</param>
/// <param name="UnitMinX">The least x of the cells the unit may fill.</param>
/// <param name="UnitMinZ">The least z of the cells the unit may fill.</param>
/// <param name="UnitMaxX">The greatest x of the cells the unit may fill.</param>
/// <param name="UnitMaxZ">The greatest z of the cells the unit may fill.</param>
public sealed record ComposeEnvelope(
    FoldMode Symmetry,
    int Teams,
    int PlayersPerTeam,
    string Band,
    int Cell,
    int Surface,
    int LaneWidth,
    int WoolLaneWidth,
    int BoardWidthBlocks,
    int BoardLengthBlocks,
    double LandPerTeam,
    int UnitMinX,
    int UnitMinZ,
    int UnitMaxX,
    int UnitMaxZ)
{
    /// <summary>The land budget in cells — the band's whole measured land for one team's half of a board.</summary>
    public double BudgetCells => LandPerTeam / (Cell * (double)Cell);

    /// <summary>The land one team may spend on its own side of the crossing, in cells.</summary>
    public double UnitBudgetCells => BudgetCells * (1 - ComposerNumbers.CrossingLand.Low!.Value);

    /// <summary>The land both teams give the stones of the crossing, in cells.</summary>
    public double MidLandCells => BudgetCells * 2 * ComposerNumbers.CrossingLand.Low!.Value;

    /// <summary>How many cells of boxes hold the land of one team, a form leaving a part of its box empty.</summary>
    public double BoxLand() => UnitBudgetCells / ComposerNumbers.FormCover.Low!.Value;

    /// <summary>How many cells of boxes hold <paramref name="share"/> of it.</summary>
    public double BoxLand(Limit share) => BoxLand() * share.Low!.Value;

    /// <summary>The board's symmetry, about the centre at the origin.</summary>
    public Fold Fold => new(Symmetry);
}

/// <summary>
/// Stage one of composition: derive the board-wide globals from nothing but the player count and team
/// shape (G8's land coupling), before any geometry is grown. Pure aside from its <see cref="ComposeRng"/>
/// draws, which happen in one fixed order — <b>sampling order is part of the golden contract</b>: (1) the
/// fanned-board coverage ratio, (2) the 2-team board aspect (skipped for 4 teams, whose board is square).
/// </summary>
public static class Envelope
{
    public static ComposeEnvelope Derive(ComposeRequest request, ComposeRng rng)
    {
        var band = SizeBands.Of(request.PlayersPerTeam);
        var landPerTeam = ComposerNumbers.TeamLand.Of(band).Low!.Value;

        var coverage = rng.NextDouble(ComposerNumbers.BoardCover.Low!.Value, ComposerNumbers.BoardCover.High!.Value);
        var fannedArea = request.Teams * landPerTeam / coverage;

        int boardWidthBlocks, boardLengthBlocks;
        if (request.Teams == 4)
        {
            var side = Within(ComposerNumbers.BoardSide, Math.Sqrt(fannedArea));
            boardWidthBlocks = boardLengthBlocks = (int)Math.Round(side);
        }
        else
        {
            var aspect = rng.NextDouble(ComposerNumbers.BoardAspect.Low!.Value, ComposerNumbers.BoardAspect.High!.Value);
            var width = Within(ComposerNumbers.BoardWidth, Math.Sqrt(fannedArea / aspect));
            var length = Within(ComposerNumbers.BoardLength, fannedArea / width);
            boardWidthBlocks = (int)Math.Round(width);
            boardLengthBlocks = (int)Math.Round(length);
        }

        var symmetry = request.Symmetry;
        var frame = Frame.OfFold(symmetry);
        var cell = request.Cell;
        var boardWidthCells = Math.Max(1, (int)Math.Round(boardWidthBlocks / (double)cell));
        var boardLengthCells = Math.Max(1, (int)Math.Round(boardLengthBlocks / (double)cell));

        // The authored unit's cell bounds: for rot_180/mirror_z/rot_90 the board's z-extent is the doubled
        // (length) axis and the unit gets half of it (u), with the full x-extent as its cross range (v); for
        // mirror_x the roles of x/z swap per Frame. rot_90's board is square, so length==width and this bound
        // is really a generous bounding box for the wedge — the grower's fan-overlap check is the real limit.
        var margin = ComposerNumbers.CrossingHalf.LeastCells(cell);
        var uMax = Math.Max(margin + 1, boardLengthCells / 2);
        var vHalf = Math.Max(1, boardWidthCells / 2);
        var bounds = frame.ToMap(new ColumnRect(-vHalf, margin, vHalf, uMax));

        return new ComposeEnvelope(
            symmetry, request.Teams, request.PlayersPerTeam, band, cell, Surface: 9,
            Lane(ComposerNumbers.Lane), Lane(ComposerNumbers.WoolLane),
            boardWidthBlocks, boardLengthBlocks, landPerTeam,
            bounds.MinX, bounds.MinZ, bounds.MinX + bounds.Width, bounds.MinZ + bounds.Depth);

        int Lane(IReadOnlyDictionary<string, Limit> widths) =>
            Math.Max(ComposerNumbers.NarrowestLane.LeastCells(cell), widths.Of(band).NearestCells(cell));

        static double Within(Limit limit, double value) => Math.Clamp(value, limit.Low!.Value, limit.High!.Value);
    }
}
