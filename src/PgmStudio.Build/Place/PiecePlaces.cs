using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Which blocks an id names, off the log, the halls and the stacked water.</summary>
public static class PiecePlaces
{
    private static readonly string[] Sought = [PieceKinds.Shape, PieceKinds.Modifier, PieceKinds.Carve, PieceKinds.Fluid];

    /// <summary>The blocks of an id, on every image.</summary>
    /// <param name="log">The log as it stands.</param>
    /// <param name="halls">The sections whose floor and roof an id may name.</param>
    /// <param name="stacked">The water that modifiers made, or null.</param>
    /// <param name="id">The id of a shape, a modifier, a fluid or a house.</param>
    /// <param name="parts">Parts of a house or hall, or null for all.</param>
    public static IReadOnlyDictionary<Column, CourseSet> Of(WorldProvenance log, IReadOnlyList<Enclosure> halls, StackedWater? stacked,
        string id, IReadOnlyList<string>? parts)
    {
        var places = new Dictionary<Column, CourseSet>();
        void Add(Column cell, CourseSet courses) => places[cell] = places.GetValueOrDefault(cell).Union(courses);
        if (log.Pieces.Where(piece => piece.Id.Kind == PieceKinds.House && piece.Id.Unit == id).ToList() is { Count: > 0 } houses)
        {
            foreach (var house in houses)
                foreach (var (cell, courses) in OwnedBy(log, house.Id, parts)) Add(cell, courses);
            return places;
        }
        var named = halls.Where(hall => hall.Id == id || hall.Shapes.Contains(id)).ToList();
        if (named.Count > 0)
            foreach (var (cell, courses) in named.SelectMany(hall => (parts ?? Enclosure.PaintedParts).SelectMany(hall.CoursesOf)))
                Add(cell, courses.Intersect(RuledGround.HallGroundAt(log, cell)));
        if (named.Count > 0 && parts is not null) return places;
        foreach (var step in log.Steps.Where(step => step.Piece.Unit == id && Array.IndexOf(Sought, step.Piece.Kind) >= 0))
            foreach (var part in step.Laid.Concat(step.Removed).Where(part => part.Name != StampParts.Bed))
                foreach (var (cell, courses) in part.Columns) Add(cell, courses);
        foreach (var step in log.Steps.Where(step => parts is null && step.Piece.Kind == PieceKinds.Paint && step.Piece.Unit == TerrainThemeScope.MaterialName(id)))
            foreach (var (cell, courses) in step.Coloured.SelectMany(part => part.Columns)) Add(cell, courses);
        if (stacked?.Columns is { } stack)
            foreach (var (cell, courses) in log.PlacesOf(FluidOperations.StackWaterPiece, StampParts.Opened, StampParts.Fluid, StampParts.Fall))
                if (stack.GetValueOrDefault(cell).Body == id) Add(cell, courses);
        return places;
    }

    /// <summary>The blocks a house piece owns, of the parts named or of all of them.</summary>
    public static IReadOnlyDictionary<Column, CourseSet> OwnedBy(WorldProvenance log, PieceId house, IReadOnlyList<string>? parts)
    {
        if (parts is null) return log.BlocksOf(house);
        var owned = new Dictionary<Column, CourseSet>();
        foreach (var part in parts)
            foreach (var (cell, courses) in log.BlocksOf(house, $"{StampParts.House}/{part}")) owned[cell] = owned.GetValueOrDefault(cell).Union(courses);
        return owned;
    }
}
