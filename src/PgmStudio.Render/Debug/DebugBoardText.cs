using System.Globalization;
using System.Text;
using PgmStudio.Geom;

namespace PgmStudio.Render.Debug;

/// <summary>What a <see cref="DebugBoard"/> shows, as lines of text: its colours with their columns, then its regions, routes, distances and marks.</summary>
public static class DebugBoardText
{
    public static string Render(DebugBoard board, DebugView view = default)
    {
        var crop = DebugPainter.CropOf(board, view);
        var (across, down) = board.Plane switch
        {
            DebugPlane.CutAlongX => ("x", "y"),
            DebugPlane.CutAlongZ => ("z", "y"),
            _ => ("x", "z"),
        };
        string Box(ColumnRect rect) => Invariant($"{across} {rect.MinX}..{rect.LastX} {down} {rect.MinZ}..{rect.LastZ}");

        var text = new StringBuilder();
        text.AppendLine($"{(board.Title.Length > 0 ? board.Title : "board")}: {Box(crop)}, both ends included");
        if (board.Heights is not null && board.Heights.Where(entry => crop.Contains(entry.Key.X, entry.Key.Z)).Select(entry => entry.Value).ToList() is { Count: > 0 } heights)
            text.AppendLine(Invariant($"ground heights {heights.Min()}..{heights.Max()}"));

        var rows = new List<(string Color, string Label, IReadOnlyCollection<(int X, int Z)> Columns)>
        {
            ("hatched", "roofed", [.. board.Covered]),
        };
        rows.AddRange(board.ColumnSets.Select(set => (set.Color, set.Label, set.Blocks)));
        foreach (var (color, label, columns) in rows)
            if (columns.Where(column => crop.Contains(column.X, column.Z)).ToList() is { Count: > 0 } shown)
                text.AppendLine(Invariant($"{color,-8} {shown.Count,6}  {label}  ({Box(ColumnRect.Around(shown))})"));

        foreach (var region in board.Regions.Where(region => region.Blocks.Intersect(crop) is not null))
            text.AppendLine($"region {Named(region.Label, region.Kind)}: {Box(region.Blocks)}");
        foreach (var path in board.Paths.Where(path => path.Blocks.Count > 0))
            text.AppendLine(Invariant($"route {path.Label}: {path.Blocks[0].X},{path.Blocks[0].Z} to {path.Blocks[^1].X},{path.Blocks[^1].Z}"));
        foreach (var distance in board.Distances)
            text.AppendLine(Invariant($"distance {distance.Label}: {distance.From.X},{distance.From.Z} to {distance.To.X},{distance.To.Z}"));
        foreach (var mark in board.Marks) text.AppendLine(Invariant($"mark {mark.Label}: {mark.X},{mark.Z}"));
        return text.ToString();
    }

    private static string Named(string label, string? kind) => label.Length > 0 ? label : kind ?? "";

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
