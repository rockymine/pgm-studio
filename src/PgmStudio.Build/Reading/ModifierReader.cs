using PgmStudio.Build.Change;
using PgmStudio.Build.Brushes;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>Reads a stated modifier as the ground solve runs it, and a stated outline as the operations measure it.</summary>
internal static class ModifierReader
{
    /// <summary>A modifier as the ground solve runs it over <paramref name="areas"/>, or null where it moves no ground.</summary>
    internal static ModifierSpec? SpecOf(SketchModifierJson modifier, IReadOnlyList<MaskArea> areas)
    {
        ModifierOp? op = modifier.Op switch
        {
            ModifierOps.Mound => ModifierOp.Mound,
            ModifierOps.Crater => ModifierOp.Crater,
            ModifierOps.Level => ModifierOp.Level,
            ModifierOps.Noise => ModifierOp.Noise,
            ModifierOps.Ridge => ModifierOp.Ridge,
            ModifierOps.Butte => ModifierOp.Butte,
            ModifierOps.Spire => ModifierOp.Spire,
            ModifierOps.Scarp => ModifierOp.Scarp,
            ModifierOps.Canyon => ModifierOp.Canyon,
            ModifierOps.River => ModifierOp.River,
            ModifierOps.Lake => ModifierOp.Lake,
            ModifierOps.Road => ModifierOp.Road,
            ModifierOps.Gullies => ModifierOp.Gullies,
            ModifierOps.Warp => ModifierOp.Warp,
            ModifierOps.Profile => ModifierOp.Profile,
            ModifierOps.Coast => ModifierOp.Coast,
            ModifierOps.Lumps => ModifierOp.Lumps,
            ModifierOps.Shatter => ModifierOp.Shatter,
            _ => null,
        };
        if (op is null) return null;

        return new ModifierSpec
        {
            Op = op.Value,
            Mode = modifier.Mode switch
            {
                ModifierModes.Lift => ModifierMode.Lift,
                ModifierModes.Cut => ModifierMode.Cut,
                _ => ModifierMode.Unrestricted,
            },
            Areas = areas,
            Rise = modifier.Rise, Power = modifier.Power, Soft = modifier.Soft, Join = modifier.Join,
            Floor = modifier.Floor, Flat = modifier.Flat, Slope = modifier.Slope, Melt = modifier.Melt,
            Top = modifier.Top, Inner = modifier.Inner, Outer = modifier.Outer,
            Wander = modifier.Wander, Cliff = modifier.Cliff, Talus = modifier.Talus, Apron = modifier.Apron,
            Jag = modifier.Jag, Taper = modifier.Taper, Height = modifier.Height, Side = modifier.Side,
            Depth = modifier.Depth, Bed = modifier.Bed, Wall = modifier.Wall, Ledges = modifier.Ledges,
            Water = modifier.Water, Bank = modifier.Bank, Level = modifier.Level, Shore = modifier.Shore,
            Grade = modifier.Grade, Shoulder = modifier.Shoulder, Count = modifier.Count,
            Sharpness = modifier.Sharpness, Amount = modifier.Amount, Cell = modifier.Cell,
            Sizes = modifier.Sizes?.Select(size => new NoiseSize(size.Cell, size.Octaves, size.Rise)).ToList(),
            Steps = modifier.Steps?.Select(step => new ProfileStep(step.Start, step.End, step.Rise)).ToList(),
            Shelf = modifier.Shelf, Across = RangeOf(modifier.Across), Heights = RangeOf(modifier.Heights),
            Stretch = RangeOf(modifier.Stretch), Angle = modifier.Angle, Tilt = modifier.Tilt, Gap = modifier.Gap,
            Seed = modifier.Seed,
        };
    }

    private static (double Least, double Most)? RangeOf(double[]? stated) => stated switch
    {
        [var only] when double.IsFinite(only) => (only, only),
        [var first, var second, ..] when double.IsFinite(first) && double.IsFinite(second) =>
            (Math.Min(first, second), Math.Max(first, second)),
        _ => null,
    };

    /// <summary>One outline as the operations measure it, or null where the document states too little to draw one.</summary>
    internal static MaskArea? AreaOf(MaskAreaJson area)
    {
        switch (area.Kind)
        {
            case MaskKinds.Board:
                return MaskArea.Board;
            case MaskKinds.Ellipse:
                if (area.At is not { Length: >= 2 } at) return null;
                var (radiusX, radiusZ) = (area.Rx ?? area.Rz ?? 0, area.Rz ?? area.Rx ?? 0);
                if (!(radiusX > 0) || !(radiusZ > 0) || !double.IsFinite(at[0]) || !double.IsFinite(at[1])) return null;
                return MaskArea.Of(Shape.Ellipse(at[0], at[1], radiusX, radiusZ, area.Angle ?? 0));
            case MaskKinds.Polygon:
                if (area.Points is not { Length: >= 3 } points || points.Any(point => point is not { Length: >= 2 })) return null;
                return MaskArea.Of(Shape.Polygon(points));
            case MaskKinds.Line:
                if (area.Points is not { Length: >= 2 } path || path.Any(point => point is not { Length: >= 2 })
                    || !(area.Width > 0) || path.Any(point => !double.IsFinite(point[0]) || !double.IsFinite(point[1])))
                    return null;
                return MaskArea.Of(Shape.Line(path, area.Width.Value / 2));
            default:
                return null;
        }
    }
}
