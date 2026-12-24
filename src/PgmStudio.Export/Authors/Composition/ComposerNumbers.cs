using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Authors.Composition;

/// <summary>How often a draw comes out one way.</summary>
/// <param name="Name">What the draw decides.</param>
/// <param name="Share">The share of draws that do.</param>
public sealed record Chance(string Name, double Share);

/// <summary>Every number the composer works with: the sizes and shares of each role, and the chances of each draw.</summary>
public static class ComposerNumbers
{
    /// <summary>How often a board is drawn before its request is refused.</summary>
    public static readonly Limit Attempts = Limit.Most("attempts at a board", 60, MeasureUnit.Count, "attempts");

    /// <summary>The land of one team, by size band.</summary>
    public static readonly IReadOnlyDictionary<string, Limit> TeamLand = ByBand("land of a team", MeasureUnit.Columns, 2250, 4025, 7075, 8730);

    /// <summary>The width of a lane, by size band.</summary>
    public static readonly IReadOnlyDictionary<string, Limit> Lane = ByBand("lane width", MeasureUnit.Blocks, 12, 14, 16, 16);

    /// <summary>The least width of any lane.</summary>
    public static readonly Limit NarrowestLane = Limit.Least("narrowest lane", 8, MeasureUnit.Blocks);

    /// <summary>The land a team may come out with, against the land it is owed.</summary>
    public static readonly Limit LandSpent = new("land spent", 0.70, 1.30, MeasureUnit.Share);

    /// <summary>How much of a box its form covers.</summary>
    public static readonly Limit FormCover = Limit.Exactly("box covered by its form", 0.75, MeasureUnit.Share);

    /// <summary>How much of a board its land covers.</summary>
    public static readonly Limit BoardCover = new("board covered by land", 0.30, 0.42, MeasureUnit.Share);

    /// <summary>The length of a board of two teams over its width.</summary>
    public static readonly Limit BoardAspect = new("board length over width", 1.4, 2.6, MeasureUnit.Times);

    /// <summary>The width of a board of two teams.</summary>
    public static readonly Limit BoardWidth = new("board width", 40, 300, MeasureUnit.Blocks);

    /// <summary>The length of a board of two teams.</summary>
    public static readonly Limit BoardLength = new("board length", 100, 620, MeasureUnit.Blocks);

    /// <summary>The side of a board of four teams.</summary>
    public static readonly Limit BoardSide = new("board side", 90, 340, MeasureUnit.Blocks);

    /// <summary>The hub's part of its team's land.</summary>
    public static readonly Limit HubLand = Limit.Least("hub share of the land", 0.30, MeasureUnit.Share);

    /// <summary>The width of a hub over its depth.</summary>
    public static readonly Limit HubAspect = new("hub width over depth", 1.3, 2.4, MeasureUnit.Times);

    /// <summary>The depth of a hub over the width of a lane.</summary>
    public static readonly Limit HubDepth = Limit.Least("hub depth in lanes", 3, MeasureUnit.Times);

    /// <summary>How much wider than a lane a hub is.</summary>
    public static readonly Limit HubPastLane = Limit.Least("hub width past a lane", 8, MeasureUnit.Blocks);

    /// <summary>The width of a hub's arm over the width of a lane.</summary>
    public static readonly Limit HubArm = new("hub arm in lanes", 1, 2.5, MeasureUnit.Times);

    /// <summary>The bay between two arms of a hub over the width of a lane.</summary>
    public static readonly Limit HubBay = new("hub bay in lanes", 1, 2, MeasureUnit.Times);

    /// <summary>The front line's part of its team's land.</summary>
    public static readonly Limit FrontLineLand = Limit.Exactly("front line share of the land", 0.22, MeasureUnit.Share);

    /// <summary>The width of a front line.</summary>
    public static readonly Limit FrontLineWidth = Limit.Least("front line width", 16, MeasureUnit.Blocks);

    /// <summary>How far the arms of a front line reach past its spine.</summary>
    public static readonly Limit FrontLineArms = Limit.Exactly("front line arm length", 8, MeasureUnit.Blocks);

    /// <summary>The bay or notch beside an arm of a front line.</summary>
    public static readonly Limit FrontLineBay = new("front line bay", 8, 16, MeasureUnit.Blocks);

    /// <summary>What the two ends of a front line leave free, against its width.</summary>
    public static readonly Limit FrontLineEnds = Limit.Most("front line ends left free", 1.0 / 3, MeasureUnit.Share);

    /// <summary>The wider arm of a front line over the narrower.</summary>
    public static readonly Limit FrontLineArmRatio = Limit.Most("front line arms, wider over narrower", 2, MeasureUnit.Times);

    /// <summary>How far a front line reaches past the corners of its hub, both ends together.</summary>
    public static readonly Limit FrontLinePastHub = Limit.Most("front line past the hub", 8, MeasureUnit.Blocks);

    /// <summary>Each stretch a front line shares with its hub over the width of a lane.</summary>
    public static readonly Limit FrontLineShared = Limit.Least("front line shared with the hub in lanes", 1, MeasureUnit.Times);

    /// <summary>One wool's part of its team's land.</summary>
    public static readonly Limit WoolLand = Limit.Exactly("wool share of the land", 0.12, MeasureUnit.Share);

    /// <summary>The width of the lane to a wool, by size band.</summary>
    public static readonly IReadOnlyDictionary<string, Limit> WoolLane = ByBand("wool lane width", MeasureUnit.Blocks, 10, 12, 14, 14);

    /// <summary>The depth of a wool box over its lane or room; the box stays one cell under it.</summary>
    public static readonly Limit WoolDepth = Limit.Most("wool depth in lanes", 3, MeasureUnit.Times);

    /// <summary>The width of a wool box over the width of its lane.</summary>
    public static readonly Limit WoolWidth = Limit.Most("wool width in lanes", 3, MeasureUnit.Times);

    /// <summary>The entry of a donut.</summary>
    public static readonly Limit DonutEntry = Limit.Most("donut entry", 20, MeasureUnit.Blocks);

    /// <summary>The hole of a donut along the hub.</summary>
    public static readonly Limit DonutHoleAlong = Limit.Most("donut hole along the hub", 16, MeasureUnit.Blocks);

    /// <summary>The hole of a donut away from the hub.</summary>
    public static readonly Limit DonutHoleDeep = Limit.Most("donut hole away from the hub", 20, MeasureUnit.Blocks);

    /// <summary>The lane a spawn has before its room; each spawn has the least or the most of it.</summary>
    public static readonly Limit SpawnLane = new("spawn lane length", 0, 8, MeasureUnit.Blocks);

    /// <summary>The crossing's part of each team's land.</summary>
    public static readonly Limit CrossingLand = Limit.Exactly("crossing share of the land", 0.10, MeasureUnit.Share);

    /// <summary>The void between two teams where no stone stands in it.</summary>
    public static readonly Limit CrossingGap = Limit.Exactly("crossing without stones", 30, MeasureUnit.Blocks);

    /// <summary>The ground a team keeps free on its side of the middle.</summary>
    public static readonly Limit CrossingHalf = Limit.Least("half the crossing", 8, MeasureUnit.Blocks);

    /// <summary>The void between a stone and the ground before it.</summary>
    public static readonly Limit Hop = Limit.Exactly("void before a stone", 12, MeasureUnit.Blocks);

    /// <summary>The depth of a stone, by size band.</summary>
    public static readonly IReadOnlyDictionary<string, Limit> StoneDepth = ByBand("stone depth", MeasureUnit.Blocks, 16, 24, 24, 24);

    /// <summary>The void between a stone and the end of the crossing.</summary>
    public static readonly Limit StoneFromEnd = Limit.Least("stone from the end of the crossing", 4, MeasureUnit.Blocks);

    /// <summary>The stones in one row.</summary>
    public static readonly Limit StonesInRow = new("stones in a row", 1, 3, MeasureUnit.Count, "stones");

    /// <summary>The void between the crossing and any wool.</summary>
    public static readonly Limit WoolFromCrossing = Limit.Least("wool from the crossing", 8, MeasureUnit.Blocks);

    /// <summary>A team of the smallest band has a second wool.</summary>
    public static readonly Chance SecondWool = new("second wool", 0.4);

    /// <summary>A team of any other band has a third wool.</summary>
    public static readonly Chance ThirdWool = new("third wool", 0.4);

    /// <summary>A hub large enough for a ring is one.</summary>
    public static readonly Chance RingHub = new("hub is a ring", 0.85);

    /// <summary>One wall of a ring is wider than the others.</summary>
    public static readonly Chance WideWall = new("one wall of a ring is wider", 0.3);

    /// <summary>A wool has a form other than the straight lane.</summary>
    public static readonly Chance BentWool = new("wool is bent", 0.4);

    /// <summary>A bent wool is a donut.</summary>
    public static readonly Chance DonutWool = new("bent wool is a donut", 0.25);

    /// <summary>A bent wool that is no donut has two legs.</summary>
    public static readonly Chance TwoLeggedWool = new("bent wool has two legs", 0.4);

    /// <summary>The wool of a clamp lies in its corner.</summary>
    public static readonly Chance ClampCornerWool = new("wool in the corner of a clamp", 0.4);

    /// <summary>The wool of a donut lies in its corner.</summary>
    public static readonly Chance DonutCornerWool = new("wool in the corner of a donut", 0.5);

    /// <summary>The room of a straight wool lies beside its lane.</summary>
    public static readonly Chance RoomBesideLane = new("room beside the lane", 0.4);

    /// <summary>The front line is as wide as the hub.</summary>
    public static readonly Chance FullFrontLine = new("front line as wide as the hub", 0.6);

    /// <summary>The front line stands off the middle of the hub.</summary>
    public static readonly Chance ShiftedFrontLine = new("front line off the middle", 0.35);

    /// <summary>The one arm of a front line stands at its low end.</summary>
    public static readonly Chance ArmAtLowEnd = new("front line arm at the low end", 0.5);

    /// <summary>The crossing asks for two bands with a gap between them.</summary>
    public static readonly Chance SplitCrossing = new("crossing in two bands", 0.35);

    /// <summary>The stones of the crossing lie before the arms of the front lines.</summary>
    public static readonly Chance StonesBeforeArms = new("stones before the arms", 0.5);

    /// <summary>The crossing has two rows of stones.</summary>
    public static readonly Chance TwoRows = new("two rows of stones", 0.4);

    /// <summary>The limits of each role, by its <see cref="TeamRoles"/> word.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<Limit>> ByRole = new Dictionary<string, IReadOnlyList<Limit>>
    {
        [TeamRoles.Team] = [.. TeamLand.Values, .. Lane.Values, NarrowestLane, LandSpent, FormCover, BoardCover, BoardAspect, BoardWidth, BoardLength, BoardSide],
        [TeamRoles.Hub] = [HubLand, HubAspect, HubDepth, HubPastLane, HubArm, HubBay],
        [TeamRoles.FrontLine] = [FrontLineLand, FrontLineWidth, FrontLineArms, FrontLineBay, FrontLineEnds, FrontLineArmRatio, FrontLinePastHub, FrontLineShared],
        [TeamRoles.Wool] = [WoolLand, .. WoolLane.Values, WoolDepth, WoolWidth, DonutEntry, DonutHoleAlong, DonutHoleDeep],
        [TeamRoles.Spawn] = [SpawnLane],
        [TeamRoles.Crossing] = [CrossingLand, CrossingGap, CrossingHalf, Hop, .. StoneDepth.Values, StoneFromEnd, StonesInRow, WoolFromCrossing],
    };

    /// <summary>Every chance.</summary>
    public static readonly IReadOnlyList<Chance> Chances =
    [
        SecondWool, ThirdWool, RingHub, WideWall, BentWool, DonutWool, TwoLeggedWool, ClampCornerWool, DonutCornerWool, RoomBesideLane,
        FullFrontLine, ShiftedFrontLine, ArmAtLowEnd, SplitCrossing, StonesBeforeArms, TwoRows,
    ];

    /// <summary>The fewest whole cells of <paramref name="cell"/> blocks that reach the lower edge of <paramref name="limit"/>.</summary>
    public static int LeastCells(this Limit limit, int cell) => (limit.Lowest + cell - 1) / cell;

    /// <summary>The most whole cells of <paramref name="cell"/> blocks within the upper edge of <paramref name="limit"/>.</summary>
    public static int MostCells(this Limit limit, int cell) => limit.Highest / cell;

    /// <summary>The whole cells of <paramref name="cell"/> blocks nearest to the lower edge of <paramref name="limit"/>.</summary>
    public static int NearestCells(this Limit limit, double cell) => (int)Math.Round(limit.Low!.Value / cell, MidpointRounding.AwayFromZero);

    /// <summary>The limit of <paramref name="byBand"/> for a size band.</summary>
    public static Limit Of(this IReadOnlyDictionary<string, Limit> byBand, string band) => byBand[SizeBands.Canonical(band)];

    private static IReadOnlyDictionary<string, Limit> ByBand(string name, MeasureUnit unit, params double[] values) =>
        SizeBands.All.Zip(values).ToDictionary(pair => pair.First, pair => Limit.Exactly($"{name}, {pair.First}", pair.Second, unit));
}
