using PgmStudio.World;

namespace PgmStudio.Measures;

/// <summary>Takes a measure of one subject as a reading, or null where the space lacks what it reads.</summary>
/// <param name="space">What may be read.</param>
/// <param name="subject">The one piece or part measured.</param>
/// <param name="against">The word measured to.</param>
/// <param name="reach">The farthest value looked for.</param>
public delegate Reading? TakesReading(Space space, Subject subject, string against, int reach);

internal static class Readings
{
    internal static Reading? Across(Space space, Subject subject, string against, int reach)
    {
        if (space.Regions is null && Array.IndexOf(Vocabulary.PlayRegions.All, against) >= 0) return null;
        if (Distance.Across(space, subject, against, reach) is not { } near) return new Reading();
        var blocks = subject.BlocksIn(space.Record).OrderBy(column => column.Key).Select(column => (column.Key.X, column.Value.Lowest, column.Key.Z));
        return new Reading(Value: near.Columns, Where: [.. blocks], Against: near.Piece ?? Subject.Region(against),
            Says: $"{near.Columns} columns from {near.Piece?.ToString() ?? against} at ({near.At.X}, {near.At.Z})");
    }
}
