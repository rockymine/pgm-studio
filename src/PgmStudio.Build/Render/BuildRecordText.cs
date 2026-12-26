using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>The build record as a table of characters: one row per step in build order, then the dressing's routes and clipped blocks.</summary>
public static class BuildRecordText
{
    /// <summary>The whole record.</summary>
    /// <param name="name">The map's name.</param>
    /// <param name="provenance">The record.</param>
    /// <param name="dressing">The props' clipped blocks.</param>
    /// <param name="called">A step's own name where it differs from <see cref="BuildStep.Name"/>, or null.</param>
    public static string Of(string name, WorldProvenance provenance, DressingPlacement dressing, Func<BuildStep, string?>? called = null)
    {
        var written = new System.Text.StringBuilder();
        written.AppendLine($"=== build record of {name}: {provenance.Steps.Count} steps ===");
        Table(written, provenance.Steps, called);
        var paths = provenance.Pieces.Where(piece => piece.Id.Kind == PieceKinds.Path && piece.Shape is not null).ToList();
        written.AppendLine($"=== paths: {paths.Count} ===");
        written.AppendLine($"     {"path",-16} {"image",5}  {"from",-12}  {"to",-12}  {"line",5}  {"painted",7}");
        foreach (var (id, line) in paths.Select(path => (path.Id, path.Shape!.Centreline())))
            written.AppendLine($"     {id.Unit,-16} {id.Image,5}  "
                + $"{$"({line[0].X}, {line[0].Z})",-12}  {$"({line[^1].X}, {line[^1].Z})",-12}  "
                + $"{line.Count,5}  {provenance.BlocksOf(id).Sum(column => column.Value.Count),7}");

        var clipped = dressing.Clips.Select(clip => clip.Owner).Distinct().Count();
        written.AppendLine($"=== clips: {dressing.Clips.Count} blocks of {clipped} prop images did not land ===");
        written.AppendLine($"     {"prop",-16} {"image",5}  {"block",-16}  {"wanted",-20}  {"stood",-20}");
        foreach (var clip in dressing.Clips)
            written.AppendLine($"     {clip.Owner.Unit,-16} {clip.Owner.Image,5}  {$"({clip.X}, {clip.Y}, {clip.Z})",-16}  "
                + $"{PgmStudio.Minecraft.Palette.Blocks.Name(clip.Wanted, 0),-20}  {PgmStudio.Minecraft.Palette.Blocks.Name(clip.Stood, 0),-20}");
        return written.ToString();
    }

    /// <summary>The steps that answer a question, under a line saying what was asked and what they hold.</summary>
    /// <param name="name">The map's name.</param>
    /// <param name="asked">The question's words as they were stated.</param>
    /// <param name="steps">The steps cut to the question.</param>
    /// <param name="called">A step's own name where it differs from <see cref="BuildStep.Name"/>, or null.</param>
    public static string Asked(string name, string asked, IReadOnlyList<BuildStep> steps, Func<BuildStep, string?>? called = null)
    {
        var written = new System.Text.StringBuilder();
        written.AppendLine($"=== build record of {name}, asked {asked}: {steps.Count} steps, "
            + $"{steps.Sum(step => Blocks(step.Laid.SelectMany(part => part.Columns)))} laid, "
            + $"{steps.Sum(step => Blocks(step.Coloured.SelectMany(part => part.Columns)))} painted, "
            + $"{steps.Sum(step => Blocks(step.Removed.SelectMany(part => part.Columns)))} removed ===");
        if (steps.Count == 0) written.AppendLine("No step of the record answers it.");
        else Table(written, steps, called);
        return written.ToString();
    }

    private static void Table(System.Text.StringBuilder written, IEnumerable<BuildStep> steps, Func<BuildStep, string?>? called)
    {
        written.AppendLine($"{"#",3}  {"stage",-11}  {"does",-7}  {"piece",-40} {"laid",7} {"painted",7} {"removed",7}  {"courses",-9}  {"x",-11}  {"z",-11}");
        foreach (var step in steps)
        {
            var (laid, coloured, removed) = (step.Laid.SelectMany(part => part.Columns).ToList(),
                step.Coloured.SelectMany(part => part.Columns).ToList(), step.Removed.SelectMany(part => part.Columns).ToList());
            var all = laid.Concat(coloured).Concat(removed).ToList();
            written.Append($"{step.Index + 1,3}  {step.Stage,-11}  {step.Operation,-7}  {called?.Invoke(step) ?? step.Name,-40} "
                + $"{Blocks(laid),7} {Blocks(coloured),7} {Blocks(removed),7}");
            if (all.Count == 0) { written.AppendLine(); continue; }
            var over = ColumnRect.Around(all.Select(column => column.Key));
            written.AppendLine("  "
                + $"{$"{all.Min(column => column.Value.Lowest)}..{all.Max(column => column.Value.Highest)}",-9}  "
                + $"{$"{over.MinX}..{over.LastX}",-11}  {$"{over.MinZ}..{over.LastZ}",-11}");
        }
    }

    private static int Blocks(IEnumerable<KeyValuePair<Column, CourseSet>> columns) => columns.Sum(column => column.Value.Count);
}
