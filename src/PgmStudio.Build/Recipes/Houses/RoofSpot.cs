using PgmStudio.Geom;
using PgmStudio.Intent;

namespace PgmStudio.Build.Recipes.Houses;

/// <summary>What a roof is over one column: how high it stands there, how the slope runs and which part of the roof it is.</summary>
/// <param name="Roof">The roof.</param>
/// <param name="At">The column.</param>
public readonly record struct RoofSpot(RoofField Roof, Column At)
{
    private const int EaveFloor = -2 * RoofField.MaxEaveDrop;

    /// <summary>Whether the roof is drawn here.</summary>
    public bool Covered => Roof.Plan.Contains(At);

    /// <summary>The course the column tops out at, a slab's own course where it is a <see cref="Half"/>.</summary>
    public int Crown => Roof.BaseY + FloorHalf(1 + Rise);

    /// <summary>Whether the block at the <see cref="Crown"/> is a slab.</summary>
    public bool Half => Roof.InHalves && Rise % 2 != 0;

    /// <summary>How many courses the column writes to close the step to its lowest neighbour.</summary>
    public int Riser
    {
        get
        {
            var riser = 1;
            foreach (var side in Sides.All)
                if (Beside(side) is { } next) riser = Math.Max(riser, Crown - next.Crown + (next.Half ? 1 : 0));
            return riser;
        }
    }

    /// <summary>The lowest course the column writes, which a wall climbs to meet.</summary>
    public int Underside => Crown - Riser + 1;

    /// <summary>The way the slope climbs from here, or null where it is level.</summary>
    public Side? Upslope
    {
        get
        {
            var (toward, highest) = ((Side?)null, Rise);
            foreach (var side in Roof.AcrossRidge.Concat(Roof.AlongRidge))
                if (Beside(side) is { } next && next.Rise > highest) (toward, highest) = (side, next.Rise);
            return toward ?? HipUpslope;
        }
    }

    /// <summary>Whether the slope carries on below this column.</summary>
    public bool StepsDown => Upslope is { } up && Beside(up.Opposite()) is { } next && next.Rise < Rise;

    /// <summary>Whether the column is on the line two slopes meet on.</summary>
    public bool OnRidge => Roof.Form != RoofForm.Flat && Crown == Roof.Peak;

    /// <summary>The side the other half of a two block wide ridge stands on, or null.</summary>
    public Side? RidgePartner
    {
        get
        {
            if (!OnRidge) return null;
            foreach (var side in Roof.AcrossRidge)
                if (Beside(side) is { OnRidge: true }) return side;
            return null;
        }
    }

    /// <summary>The way along the ridge to the nearer gable end.</summary>
    public Side NearerEnd => Roof.Plan.InFrom(Roof.AlongRidge[0], At) < Roof.Plan.InFrom(Roof.AlongRidge[1], At) ? Roof.AlongRidge[0] : Roof.AlongRidge[1];

    /// <summary>Whether the column hangs past a raked end of the roof.</summary>
    public bool PastVerge
    {
        get
        {
            var (walls, at) = (Roof.Walls, At);
            return Roof.Form is not (RoofForm.Flat or RoofForm.Hip) && Roof.AlongRidge.Any(end => walls.InFrom(end, at) < 0);
        }
    }

    private Side? HipUpslope
    {
        get
        {
            foreach (var side in Roof.AcrossRidge)
                if (Beside(side) is { } next && Roof.AlongRidge.Any(end => next.Beside(end) is { } corner && corner.Rise > next.Rise)) return side;
            return null;
        }
    }

    private int Rise
    {
        get
        {
            var (walls, at, step) = (Roof.Walls, At, Roof.Step);
            var (low, high) = (walls.InFrom(Roof.AcrossRidge[0], at), walls.InFrom(Roof.AcrossRidge[1], at));
            var (steep, shallow) = Roof.SteepIsHigh ? (high, low) : (low, high);
            return Math.Max(EaveFloor, Roof.Form switch
            {
                RoofForm.Flat => 0,
                RoofForm.Shed => Math.Min(walls.InFrom(Roof.Front, at), walls.ShortSide - 1) * step,
                RoofForm.Hip => Sides.All.Min(side => walls.InFrom(side, at)) * step,
                RoofForm.Gambrel => Gambrel(Math.Min(low, high), step),
                RoofForm.Saltbox => Math.Min(steep * (step + 1), shallow * step),
                _ => Math.Min(low, high) * step,
            });
        }
    }

    private RoofSpot? Beside(Side side) => Roof.Plan.InFrom(side, At) > 0 ? new(Roof, At.Toward(side)) : null;

    private const int QuarterOfSpan = 4;

    private int Gambrel(int inward, int step)
    {
        var breaks = Math.Max(1, (Roof.RidgeAlongX ? Roof.Walls.Depth : Roof.Walls.Width) / QuarterOfSpan);
        return inward <= breaks ? inward * (step + 1) : breaks * (step + 1) + (inward - breaks) * step;
    }

    private static int FloorHalf(int halves) => (int)Math.Floor(halves / 2.0);
}
