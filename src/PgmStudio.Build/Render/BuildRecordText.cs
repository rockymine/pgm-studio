using PgmStudio.Build.Dressing;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>The build record as a table of characters: one row per step in build order, then the dressing's routes and clipped blocks.</summary>
public static class BuildRecordText
{
    public static string Of(string name, WorldProvenance provenance, DressingPlacement dressing)
    {
        var written = new System.Text.StringBuilder();
        written.AppendLine($"=== build record of {name}: {provenance.Steps.Count} steps ===");
        written.AppendLine($"{"#",3}  {"stage",-40} {"columns",8}  {"courses",-9}  {"x",-11}  {"z",-11}");
        for (var index = 0; index < provenance.Steps.Count; index++)
        {
            var step = provenance.Steps[index];
            if (step.Courses.Count == 0)
            {
                written.AppendLine($"{index + 1,3}  {step.Named,-40} {0,8}  {"-",-9}  {"-",-11}  {"-",-11}");
                continue;
            }
            var cells = step.Courses.Keys;
            var courses = $"{step.Courses.Values.Min(set => set.Lowest)}..{step.Courses.Values.Max(set => set.Highest)}";
            var laid = ColumnRect.Around(cells.Select(cell => (cell.X, cell.Z)));
            var xs = $"{laid.MinX}..{laid.LastX}";
            var zs = $"{laid.MinZ}..{laid.LastZ}";
            written.AppendLine($"{index + 1,3}  {step.Named,-40} {step.Courses.Count,8}  {courses,-9}  {xs,-11}  {zs,-11}");
        }
        written.AppendLine($"=== routes: {dressing.Routes.Count} ===");
        written.AppendLine($"     {"stroke",-16} {"image",5}  {"road",-4}  {"from",-12}  {"to",-12}  {"line",5}  {"paved",6}");
        foreach (var route in dressing.Routes)
            written.AppendLine($"     {route.Owner.Unit,-16} {route.Owner.Image,5}  {(route.ClaimsGround ? "yes" : "no"),-4}  "
                + $"{$"({route.From.X}, {route.From.Z})",-12}  {$"({route.To.X}, {route.To.Z})",-12}  "
                + $"{route.Line.Count,5}  {route.Paved(provenance).Count,6}");

        var clipped = dressing.Clips.Select(clip => clip.Owner).Distinct().Count();
        written.AppendLine($"=== clips: {dressing.Clips.Count} blocks of {clipped} prop images did not land ===");
        written.AppendLine($"     {"prop",-16} {"image",5}  {"block",-16}  {"wanted",-20}  {"stood",-20}");
        foreach (var clip in dressing.Clips)
            written.AppendLine($"     {clip.Owner.Unit,-16} {clip.Owner.Image,5}  {$"({clip.X}, {clip.Y}, {clip.Z})",-16}  "
                + $"{BlockPalette.Name(clip.Wanted, 0),-20}  {BlockPalette.Name(clip.Stood, 0),-20}");
        return written.ToString();
    }
}
