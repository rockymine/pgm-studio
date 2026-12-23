using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Measures;

/// <summary>How wide the build areas and water lanes of the intent are.</summary>
public static class StatedZones
{
    /// <summary>Every stated area and water lane, images left out, with its shorter side, or null without a board reading.</summary>
    public static IReadOnlyList<(PieceArea Area, bool Water, int Across)>? Across(Space space) =>
        space is not { Board: not null, Standing.Intent: { } intent } ? null
        :
        [
            .. (intent.Build?.Areas ?? []).Authored(intent.Symmetry).Select(area => (area, false, area.Columns().Bounds.ShortSide)),
            .. (intent.WaterLanes?.Rects ?? []).Authored(intent.Symmetry).Select(lane => (lane, true, lane.Columns().Bounds.ShortSide)),
        ];
}
