using PgmStudio.Minecraft.Anvil;

namespace PgmStudio.Minecraft.Render;

/// <summary>The build record as a table of characters: one row per step, in build order, with how many columns it
/// wrote, the lowest and the highest course it set, and the x and z it reached.</summary>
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
            var courses = $"{step.Spans.Values.Min(span => span.Floor)}..{step.Spans.Values.Max(span => span.Top)}";
            var xs = $"{cells.Min(cell => cell.X)}..{cells.Max(cell => cell.X)}";
            var zs = $"{cells.Min(cell => cell.Z)}..{cells.Max(cell => cell.Z)}";
            written.AppendLine($"{index + 1,3}  {step.Stage,-24} {step.Spans.Count,8}  {courses,-9}  {xs,-11}  {zs,-11}");
        }
        return written.ToString();
    }
}
