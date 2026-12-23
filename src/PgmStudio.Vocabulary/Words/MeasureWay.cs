using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>How a measure is taken.</summary>
[JsonConverter(typeof(WordConverter<MeasureWay>))]
public enum MeasureWay
{
    /// <summary>A straight line through space.</summary>
    StraightLine,

    /// <summary>Over the plan by the steps from column to column, heights left out: 1 to the column beside.</summary>
    FlatLine,

    /// <summary>Over the plan by the columns between two things, heights left out: 0 to the one beside.</summary>
    Gap,

    /// <summary>From block to neighbouring block.</summary>
    Steps,

    /// <summary>The shortest walk, however many blocks a player places on it.</summary>
    ShortestWalk,

    /// <summary>The walk that asks for the fewest placed blocks, the shortest of those.</summary>
    FewestBlocksWalk,

    /// <summary>The shortest walk without a placed block, where there is one.</summary>
    WalkOnFoot,

    /// <summary>The shortest walk where placed blocks, falls and jumps count as walking too.</summary>
    CarefulWalk,

    /// <summary>Up and down in one column.</summary>
    Column,

    /// <summary>Over all columns covered.</summary>
    Area,

    /// <summary>From a column to the one beside it.</summary>
    Neighbours,

    /// <summary>Along a line or an edge.</summary>
    Along,

    /// <summary>Across a line or an edge.</summary>
    Across,

    /// <summary>From outermost block to outermost block.</summary>
    Box,

    /// <summary>By counting.</summary>
    Count,

    /// <summary>From the top up.</summary>
    Upwards,

    /// <summary>From the bottom down.</summary>
    Underneath,

    /// <summary>Between floor and roof.</summary>
    Inside,

    /// <summary>On the six faces of a block.</summary>
    Faces,

    /// <summary>Along one line of sight.</summary>
    Line,

    /// <summary>From all around.</summary>
    Around,

    /// <summary>In the direction a player looks or walks.</summary>
    Ahead,

    /// <summary>Where two things cover the same columns.</summary>
    Overlap,

    /// <summary>Along the line two things touch at.</summary>
    Contact,
}

/// <summary>Which ways each measure may be taken.</summary>
public static class MeasureWays
{
    /// <summary>The ways that are a walk of a player, each another choice of route.</summary>
    public static readonly IReadOnlyList<MeasureWay> Walks = [MeasureWay.ShortestWalk, MeasureWay.FewestBlocksWalk, MeasureWay.WalkOnFoot, MeasureWay.CarefulWalk];

    /// <summary>The ways of <paramref name="measure"/>.</summary>
    public static IReadOnlyList<MeasureWay> Of(MeasureName measure) => measure switch
    {
        MeasureName.Distance => [MeasureWay.StraightLine, MeasureWay.FlatLine, MeasureWay.Gap, MeasureWay.Steps, .. Walks, MeasureWay.Along],
        MeasureName.HeightDifference => [MeasureWay.Column, MeasureWay.Area, MeasureWay.Neighbours, MeasureWay.Along, MeasureWay.Across, .. Walks, MeasureWay.Underneath],
        MeasureName.Extent => [MeasureWay.Column, MeasureWay.Box, MeasureWay.Along, MeasureWay.Across, MeasureWay.Count, MeasureWay.Overlap, MeasureWay.Contact],
        MeasureName.Cover => [MeasureWay.Upwards, MeasureWay.Underneath, MeasureWay.Neighbours, MeasureWay.Overlap, MeasureWay.Inside, MeasureWay.Faces],
        _ => [MeasureWay.Line, MeasureWay.Around, MeasureWay.Ahead, MeasureWay.Faces],
    };
}
