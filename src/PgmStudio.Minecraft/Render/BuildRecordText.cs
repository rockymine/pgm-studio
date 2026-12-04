using PgmStudio.Minecraft.Anvil;

namespace PgmStudio.Minecraft.Render;

/// <summary>The build record as a table of characters: one row per step, in build order, with how many columns it
/// wrote, the lowest and the highest course it set, and the x and z it reached; then what the paint stage decided,
/// one row per layer, theme, band and rule with the columns it holds; then every route the props stage laid, with
/// its ends and how many of its courses still carry its paving.</summary>
public static class BuildRecordText
{
    public static string Of(string name, WorldProvenance provenance)
    {
        var written = new System.Text.StringBuilder();
        written.AppendLine($"=== build record of {name}: {provenance.Steps.Count} steps ===");
        written.AppendLine($"{"#",3}  {"stage",-24} {"columns",8}  {"courses",-9}  {"x",-11}  {"z",-11}");
        for (var index = 0; index < provenance.Steps.Count; index++)
        {
            var step = provenance.Steps[index];
            if (step.Spans.Count == 0)
            {
                written.AppendLine($"{index + 1,3}  {step.Stage,-24} {0,8}  {"-",-9}  {"-",-11}  {"-",-11}");
                continue;
            }
            var cells = step.Spans.Keys;
            var courses = $"{step.Spans.Values.Min(span => span.Floor)}..{step.Spans.Values.Max(span => span.TopCourse)}";
            var xs = $"{cells.Min(cell => cell.X)}..{cells.Max(cell => cell.X)}";
            var zs = $"{cells.Min(cell => cell.Z)}..{cells.Max(cell => cell.Z)}";
            written.AppendLine($"{index + 1,3}  {step.Stage,-24} {step.Spans.Count,8}  {courses,-9}  {xs,-11}  {zs,-11}");
        }
        var painted = provenance.Painted
            .SelectMany(layer => layer.Value.Select(cell => (Layer: layer.Key, Paint: cell.Value, Cell: cell.Key)))
            .GroupBy(entry => (entry.Layer, entry.Paint))
            .OrderBy(group => group.Key.Layer, StringComparer.Ordinal).ThenByDescending(group => group.Count())
            .ToList();
        written.AppendLine($"=== paint: {painted.Sum(group => group.Count())} columns, {painted.Count} decisions ===");
        written.AppendLine($"     {"layer",-12} {"theme",-20} {"surface",-8} {"rule",-12} {"columns",8}  {"x",-11}  {"z",-11}");
        foreach (var group in painted)
        {
            var (layer, paint) = group.Key;
            var xs = $"{group.Min(entry => entry.Cell.X)}..{group.Max(entry => entry.Cell.X)}";
            var zs = $"{group.Min(entry => entry.Cell.Z)}..{group.Max(entry => entry.Cell.Z)}";
            written.AppendLine($"     {layer,-12} {paint.Theme,-20} {paint.Surface.ToString().ToLowerInvariant(),-8} "
                + $"{paint.Rule ?? "-",-12} {group.Count(),8}  {xs,-11}  {zs,-11}");
        }

        written.AppendLine($"=== routes: {provenance.Routes.Count} ===");
        written.AppendLine($"     {"stroke",-16} {"image",5}  {"road",-4}  {"from",-12}  {"to",-12}  {"line",5}  {"paved",6}");
        foreach (var route in provenance.Routes)
            written.AppendLine($"     {route.Owner.Unit,-16} {route.Owner.Image,5}  {(route.ClaimsGround ? "yes" : "no"),-4}  "
                + $"{$"({route.From.X}, {route.From.Z})",-12}  {$"({route.To.X}, {route.To.Z})",-12}  "
                + $"{route.Line.Count,5}  {route.Paved.Count,6}");
        return written.ToString();
    }
}
