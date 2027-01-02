using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>A block list laid into walls, drawn from the front: x along the wall, y up and z into it.</summary>
/// <param name="Rows">Its blocks, in the frame of a wall that faces north.</param>
/// <param name="Every">How far apart its places start along a wall.</param>
public sealed record WallPattern(IReadOnlyList<BlockRow> Rows, int Every)
{
    /// <summary>Whether a place lays what the wall holds of it, hung from its top.</summary>
    public bool Cut { get; init; }

    /// <summary>How many blocks of wall it spans.</summary>
    public int Width { get; } = Rows.Max(row => row.At.X) - Rows.Min(row => row.At.X) + 1;

    /// <summary>How many courses it stands.</summary>
    public int Courses { get; } = BlockRow.Courses(Rows);

    /// <summary>The rows from their own corner: 0, 0, 0 is the first block along, lowest and at the face.</summary>
    public IReadOnlyList<BlockRow> FromCorner { get; } = Cornered(Rows);

    private static List<BlockRow> Cornered(IReadOnlyList<BlockRow> rows)
    {
        var (west, low, front) = (rows.Min(row => row.At.X), rows.Min(row => row.At.Y), rows.Min(row => row.At.Z));
        return [.. rows.Select(row =>
        {
            var cell = row.At.Column.Shifted(-west, -front);
            return row with { At = new BlockPlace(cell.X, row.At.Y - low, cell.Z) };
        })];
    }
}

/// <summary>One column of a wall on the drawn side.</summary>
/// <param name="Cell">The column on the map.</param>
/// <param name="Ground">The courses its ground holds.</param>
/// <param name="Takes">The courses where the rule's masks hold.</param>
public readonly record struct PatternColumn(Column Cell, CourseSet Ground, CourseSet Takes);

/// <summary>Finds where a <see cref="WallPattern"/> lies on the walls of one piece of drawn ground.</summary>
public static class WallPatterns
{
    private static readonly Side[] Faces = [Side.North, Side.East, Side.South, Side.West];

    /// <summary>Every block the pattern lays, by map column and course, a later place over an earlier one.</summary>
    /// <param name="pattern">The block list and its spacing.</param>
    /// <param name="columns">The ground, each column by its place on the drawn side.</param>
    /// <param name="start">Where the first place along a wall begins.</param>
    /// <param name="image">The turn that carries the drawn side onto the map.</param>
    /// <param name="open">Whether nothing full stands against a map block on a side.</param>
    public static IEnumerable<LaidBlock> Of(WallPattern pattern, IReadOnlyDictionary<Column, PatternColumn> columns, Column start, Turn image,
        Func<Column, int, (int X, int Z), bool> open)
    {
        var laid = new Dictionary<(Column Cell, int Y), (int Id, int Data)>();
        foreach (var (quarters, face) in Faces.Index())
        {
            var facing = Turns.Quarters(quarters);
            var turn = facing.Then(image);
            var step = face.Outward();
            var outward = image.Direction(step.X, step.Z);
            var along = facing.Direction(1, 0);
            var alongX = along.Dx != 0;
            var lines = columns.Where(column => column.Value.Takes.Courses().Any(y => open(column.Value.Cell, y, outward)))
                .Select(column => column.Key)
                .GroupBy(cell => alongX ? cell.Z : cell.X, cell => alongX ? cell.X : cell.Z)
                .OrderBy(line => line.Key);
            foreach (var line in lines)
            {
                var from = alongX ? start.X : start.Z;
                foreach (var place in line.Select(at => (int)Math.Floor((at - from) / (double)pattern.Every)).Distinct().Order())
                {
                    var first = from + place * pattern.Every + (quarters < 2 ? 0 : pattern.Width - 1);
                    var origin = alongX ? new Column(first, line.Key) : new Column(line.Key, first);
                    if ((pattern.Cut ? Hang(origin) : Fit(origin)) is not { } blocks) continue;
                    foreach (var block in blocks) laid[(block.Cell, block.Y)] = (block.Id, block.Data);
                }
            }

            List<(BlockRow Row, Column At)> Spots(Column origin) => [.. pattern.FromCorner.Select(row =>
            {
                var (dx, dz) = facing.Direction(row.At.X, row.At.Z);
                return (row, origin.Shifted(dx, dz));
            })];

            (Column Cell, int Y, int Id, int Data) Laid(BlockRow row, Column at, int floor) =>
                (columns[at].Cell, floor + row.At.Y, row.Id, BlockGeometry.Turned(row.Id, row.Data, turn));

            List<(Column Cell, int Y, int Id, int Data)>? Hang(Column origin)
            {
                var face = Enumerable.Range(0, pattern.Width).Select(x =>
                {
                    var (dx, dz) = facing.Direction(x, 0);
                    return origin.Shifted(dx, dz);
                }).ToList();
                var highest = face.Where(columns.ContainsKey)
                    .SelectMany(at => columns[at].Ground.Courses().Where(y => Holds(columns[at], y, true)))
                    .DefaultIfEmpty(-1).Max();
                if (highest < 0) return null;
                var floor = highest - (pattern.Courses - 1);
                return [.. Spots(origin)
                    .Where(spot => columns.ContainsKey(spot.At) && Holds(columns[spot.At], floor + spot.Row.At.Y, spot.Row.At.Z == 0)
                        && (spot.Row.At.Z == 0 || InFront(origin, spot.Row, floor) && Buried(columns[spot.At].Cell, floor + spot.Row.At.Y)))
                    .Select(spot => Laid(spot.Row, spot.At, floor))];
            }

            bool Buried(Column cell, int y) => Faces.All(side =>
            {
                var step = side.Outward();
                return !open(cell, y, image.Direction(step.X, step.Z));
            });

            bool InFront(Column origin, BlockRow row, int floor)
            {
                var (dx, dz) = facing.Direction(row.At.X, 0);
                var at = origin.Shifted(dx, dz);
                return columns.ContainsKey(at) && Holds(columns[at], floor + row.At.Y, true);
            }

            List<(Column Cell, int Y, int Id, int Data)>? Fit(Column origin)
            {
                var spots = Spots(origin);
                if (spots.Any(spot => !columns.ContainsKey(spot.At))) return null;
                var anchor = spots[0];
                foreach (var course in columns[anchor.At].Ground.Courses().Order())
                {
                    var floor = course - anchor.Row.At.Y;
                    if (!spots.All(spot => Holds(columns[spot.At], floor + spot.Row.At.Y, spot.Row.At.Z == 0))) continue;
                    return [.. spots.Select(spot => Laid(spot.Row, spot.At, floor))];
                }
                return null;
            }

            bool Holds(PatternColumn column, int y, bool onFace) =>
                y >= 0 && column.Ground.Contains(y) && (!onFace || column.Takes.Contains(y) && open(column.Cell, y, outward));
        }
        return laid.Select(block => new LaidBlock(block.Key.Cell.X, block.Key.Y, block.Key.Cell.Z, block.Value.Id, block.Value.Data));
    }
}
