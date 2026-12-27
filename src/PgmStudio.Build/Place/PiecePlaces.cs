using PgmStudio.Minecraft.Anvil;
using PgmStudio.Measures;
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
    /// <param name="id">An id, or a kind or use.</param>
    /// <param name="parts">Parts of a house or hall, or null for all.</param>
    public static IReadOnlyDictionary<Column, CourseSet> Of(WorldProvenance log, IReadOnlyList<Enclosure> halls, StackedWater? stacked,
        string id, IReadOnlyList<string>? parts)
    {
        var places = new Dictionary<Column, CourseSet>();
        void Add(Column cell, CourseSet courses) => places[cell] = places.GetValueOrDefault(cell).Union(courses);
        if (log.Pieces.Where(piece => piece.Id.Kind == PieceKinds.House && (id == PieceKinds.House || piece.Id.Unit == id)).ToList() is { Count: > 0 } houses)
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
        var listed = ThingWords.Listed(id);
        foreach (var step in log.Steps.Where(step => listed ? log.Is(step.Piece, id) : step.Piece.Unit == id && Array.IndexOf(Sought, step.Piece.Kind) >= 0))
            foreach (var part in (step.Piece.Kind == PieceKinds.Path ? step.Coloured : step.Laid.Concat(step.Removed)).Where(part => part.Name != StampParts.Bed))
                foreach (var (cell, courses) in part.Columns) Add(cell, courses);
        foreach (var step in log.Steps.Where(step => parts is null && step.Piece.Kind == PieceKinds.Paint && step.Piece.Unit == TerrainThemeScope.MaterialName(id)))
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
