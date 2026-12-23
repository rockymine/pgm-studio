using System.Text.Json.Serialization;

namespace PgmStudio.Vocabulary;

/// <summary>How a measure is taken.</summary>
[JsonConverter(typeof(WordConverter<MeasureWay>))]
public enum MeasureWay
{
    /// <summary>A straight line through space.</summary>
    StraightLine,

    /// <summary>A line over the plan, heights left out.</summary>
    FlatLine,

    /// <summary>From block to neighbouring block.</summary>
    Steps,

    /// <summary>The way a player walks.</summary>
    Walk,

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

    /// <summary>Straight back from the line two things touch at.</summary>
    Depth,
}

/// <summary>Which ways each measure may be taken.</summary>
public static class MeasureWays
{
    /// <summary>The ways of <paramref name="measure"/>.</summary>
    public static IReadOnlyList<MeasureWay> Of(MeasureName measure) => measure switch
    {
        MeasureName.Distance => [MeasureWay.StraightLine, MeasureWay.FlatLine, MeasureWay.Steps, MeasureWay.Walk, MeasureWay.Along],
        MeasureName.HeightDifference => [MeasureWay.Column, MeasureWay.Area, MeasureWay.Neighbours, MeasureWay.Along, MeasureWay.Across, MeasureWay.Walk, MeasureWay.Underneath],
        MeasureName.Extent => [MeasureWay.Column, MeasureWay.Box, MeasureWay.Along, MeasureWay.Across, MeasureWay.Count, MeasureWay.Overlap, MeasureWay.Contact, MeasureWay.Depth],
        MeasureName.Cover => [MeasureWay.Upwards, MeasureWay.Underneath, MeasureWay.Neighbours, MeasureWay.Overlap, MeasureWay.Inside, MeasureWay.Faces],
        _ => [MeasureWay.Line, MeasureWay.Around, MeasureWay.Ahead, MeasureWay.Faces],
    };
}
