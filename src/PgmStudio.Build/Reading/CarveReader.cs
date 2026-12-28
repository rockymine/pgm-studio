using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>The carves of a sketch's modifier stack as pieces.</summary>
public static class CarveReader
{
    /// <summary>The carves of a layout's stack as pieces, one an image.</summary>
    public static IReadOnlyList<Piece> Of(string layoutJson)
    {
        var state = SketchLayout.Stated(layoutJson);
        var images = new SketchImages(state);
        var cut = (state?.Modifiers ?? [])
            .Select(modifier => (modifier.Id, Cut: SpecOf(modifier, images)))
            .Where(carve => carve.Cut is not null)
            .ToList();
        var names = GroundMove.Counted(cut.Select((carve, at) => string.IsNullOrWhiteSpace(carve.Id) ? $"{at + 1}" : carve.Id));
        return [.. cut.SelectMany((carve, at) => Caves(names[at], carve.Cut!, images.Fold.Frames))];
    }

    private static IEnumerable<Piece> Caves(string name, CarveSpec carve, IReadOnlyList<Frame> frames)
    {
        return carve.Areas.SelectMany(area => area.Images).Distinct().Order().Select(image =>
            new Piece(new PieceId(PieceKinds.Carve, name, image), new Placement(frames[image], new Height.Absolute(0)), Settings: carve));
    }

    private static CarveSpec? SpecOf(SketchModifierJson modifier, SketchImages images)
    {
        if (modifier.Off) return null;
        CarveOp? op = modifier.Op switch
        {
            ModifierOps.Tunnel => CarveOp.Tunnel,
            ModifierOps.Chamber => CarveOp.Chamber,
            ModifierOps.Shaft => CarveOp.Shaft,
            _ => null,
        };
        if (op is null) return null;
        var areas = images.CarvedBy(modifier.Mask);
        if (areas.Count == 0) return null;
        return new CarveSpec
        {
            Op = op.Value, Areas = areas, Floor = modifier.Floor, Height = modifier.Height,
            Cover = modifier.Cover, Mouth = modifier.Mouth,
            Brush = modifier.Brush == CarveBrushes.Tube ? CarveBrush.Tube : CarveBrush.Boulder,
            Ladder = modifier.Ladder ?? true, Seed = modifier.Seed ?? 1,
        };
    }
}
