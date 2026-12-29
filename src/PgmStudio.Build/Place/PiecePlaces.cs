using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Measures;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Place;

/// <summary>Which blocks an id names, off the log, the halls and the stacked water.</summary>
public static class PiecePlaces
{
    private static readonly string[] Sought = [PieceKinds.Shape, PieceKinds.Modifier, PieceKinds.Carve, PieceKinds.Fluid, PieceKinds.Flora];

    private static readonly string[] Goals = [PieceKinds.Destroyable, PieceKinds.Core, PieceKinds.ControlPoint, PieceKinds.FlagPost];

    /// <summary>The blocks of an id, on every image.</summary>
    /// <param name="log">The log as it stands.</param>
    /// <param name="halls">The sections whose floor and roof an id may name.</param>
    /// <param name="stacked">The water that modifiers made, or null.</param>
    /// <param name="id">An id, or a kind or use.</param>
    /// <param name="parts">The parts to take, or null for all.</param>
    public static IReadOnlyDictionary<Column, CourseSet> Of(WorldProvenance log, IReadOnlyList<Enclosure> halls, StackedWater? stacked,
        string id, IReadOnlyList<string>? parts)
    {
        var places = new Dictionary<Column, CourseSet>();
        void Add(Column cell, CourseSet courses) => places[cell] = places.GetValueOrDefault(cell).Union(courses);
        if (id == PieceKinds.Ground && parts is not null)
        {
            foreach (var (cell, courses) in log.Steps.Where(step => step.Piece.Kind == PieceKinds.Paint)
                         .SelectMany(step => step.Coloured).Where(part => part.Name is { } name && parts.Contains(name)).SelectMany(part => part.Columns))
                Add(cell, courses);
            return places;
        }
        if (id == PlayRegions.Goal)
        {
            foreach (var piece in log.Steps.Select(step => step.Piece).Where(piece => Array.IndexOf(Goals, piece.Kind) >= 0).Distinct())
                foreach (var (cell, courses) in log.BlocksOf(piece, piece.Kind == PieceKinds.Destroyable ? StampParts.Body : null)) Add(cell, courses);
            return places;
        }
        if (id == PieceKinds.Ground)
        {
            foreach (var piece in log.Steps.Select(step => step.Piece).Where(piece => piece.OfTheGround).Distinct())
                foreach (var (cell, courses) in log.BlocksOf(piece)) Add(cell, courses);
            return places;
        }
        if (log.Pieces.Where(piece => IsNamed(piece.Id, id)).ToList()
            is { Count: > 0 } standing)
        {
            foreach (var piece in standing)
                foreach (var (cell, courses) in OwnedBy(log, piece.Id, parts)) Add(cell, courses);
            return places;
        }
        var named = halls.Where(hall => hall.Id == id || hall.Shapes.Contains(id)).ToList();
        if (named.Count > 0)
            foreach (var (cell, courses) in named.SelectMany(hall => (parts ?? Enclosure.PaintedParts).SelectMany(hall.CoursesOf)))
                Add(cell, courses.Intersect(RuledGround.HallGroundAt(log, cell)));
        if (named.Count > 0 && parts is not null) return places;
        var listed = PieceKinds.Listed(id);
        foreach (var step in log.Steps.Where(step => listed ? log.Is(step.Piece, id) : step.Piece.Unit == id && Array.IndexOf(Sought, step.Piece.Kind) >= 0))
            foreach (var part in (step.Piece.Kind == PieceKinds.Path ? step.Coloured : step.Laid.Concat(step.Removed)).Where(part => part.Name != StampParts.Bed))
                foreach (var (cell, courses) in part.Columns) Add(cell, courses);
        foreach (var step in log.Steps.Where(step => parts is null && (step.Piece.Kind == PieceKinds.Path ? step.Piece.Unit == id
                     : step.Piece.Kind == PieceKinds.Paint && (step.Piece.Unit == TerrainThemeScope.MaterialName(id) || step.Piece.Unit == TerrainThemeScope.RuleName(id)))))
            foreach (var (cell, courses) in step.Coloured.SelectMany(part => part.Columns)) Add(cell, courses);
        if (stacked?.Columns is { } stack)
            foreach (var (cell, courses) in log.PlacesOf(FluidOperations.StackWaterPiece, StampParts.Opened, StampParts.Fluid, StampParts.Fall))
                if (stack.GetValueOrDefault(cell).Body == id) Add(cell, courses);
        return places;
    }

    /// <summary>Which columns hold what <paramref name="named"/> names, seen from <paramref name="seen"/>.</summary>
    public static Func<Column, (bool Holds, PieceId? Piece)> Stands(WorldProvenance log, VoxelWorld? world, IReadOnlyDictionary<string, Columns>? regions,
        IReadOnlyList<Enclosure> halls, StackedWater? stacked, string named, IReadOnlyList<string>? parts, CourseSet seen, int lowest = 0)
    {
        var space = new Space(log, world, Regions: regions);
        return parts is null ? space.Holding(Other.Called(named), seen, lowest: lowest) : space.Holding(Of(log, halls, stacked, named, parts), seen, lowest);
    }

    /// <summary>Whether <paramref name="named"/> is the id of a placed piece, or its kind.</summary>
    public static bool IsNamed(PieceId piece, string named) =>
        Array.IndexOf(PieceKinds.PaintedByParts, piece.Kind) >= 0 && (PieceKinds.Listed(named) ? piece.Kind : piece.Unit) == named;

    /// <summary>The blocks a placed piece owns, of the parts named or of all of them.</summary>
    public static IReadOnlyDictionary<Column, CourseSet> OwnedBy(WorldProvenance log, PieceId piece, IReadOnlyList<string>? parts)
    {
        if (parts is null) return log.BlocksOf(piece);
        var owned = new Dictionary<Column, CourseSet>();
        foreach (var part in parts)
            foreach (var name in new[] { part, StampParts.Of(piece.Kind, part) }.Distinct())
                foreach (var (cell, courses) in log.BlocksOf(piece, name)) owned[cell] = owned.GetValueOrDefault(cell).Union(courses);
        return owned;
    }
}
