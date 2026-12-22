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
        written.AppendLine($"{"#",3}  {"stage",-11}  {"does",-7}  {"piece",-40} {"laid",7} {"painted",7} {"removed",7}  {"courses",-9}  {"x",-11}  {"z",-11}");
        foreach (var step in provenance.Steps)
        {
            var (laid, coloured, removed) = (step.Laid.SelectMany(part => part.Columns).ToList(),
                step.Coloured.SelectMany(part => part.Columns).ToList(), step.Removed.ToList());
            var all = laid.Concat(coloured).Concat(removed).ToList();
            var over = ColumnRect.Around(all.Select(column => column.Key));
            written.AppendLine($"{step.Index + 1,3}  {step.Stage,-11}  {step.Operation,-7}  {step.Name,-40} "
                + $"{Blocks(laid),7} {Blocks(coloured),7} {Blocks(removed),7}  "
                + $"{$"{all.Min(column => column.Value.Lowest)}..{all.Max(column => column.Value.Highest)}",-9}  "
                + $"{$"{over.MinX}..{over.LastX}",-11}  {$"{over.MinZ}..{over.LastZ}",-11}");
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

    private static int Blocks(IEnumerable<KeyValuePair<(int X, int Z), CourseSet>> columns) => columns.Sum(column => column.Value.Count);
}
