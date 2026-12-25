namespace PgmStudio.Build.Render;

/// <summary>The ground no player walks to on foot, as lines of text.</summary>
public static class ReachText
{
    /// <summary>The most patches reached with blocks the text lists.</summary>
    public const int BuiltShown = 20;

    /// <summary>Every patch never reached with its reason, then the largest reached with blocks.</summary>
    public static string Render(GroundReach.Result read, int? maxBuildHeight)
    {
        var lines = new List<string>
        {
            $"places to stand: {read.OnFoot} on foot · {read.WithBlocks} with blocks · {read.NotAtAll} not at all"
            + $" · bridgeable {read.Bridged.Count} columns"
            + (maxBuildHeight is { } ceiling ? $" · build ceiling y{ceiling}" : " · no build ceiling stated"),
            "",
        };

        if (read.Unreached.Count == 0)
            lines.Add("not at all: no patch without a spawn or an objective on it.");
        else
        {
            lines.Add($"not at all: {read.Unreached.Count} patch(es) of standing ground no player can get to. None of this is "
                      + "a fault — scenery and a side observer island read exactly like this — but a shape stranded "
                      + "by accident reads like it too, and only the author can tell them apart.");
            lines.Add(Heading);
            lines.AddRange(read.Unreached.Select(Line));
        }
        if (read.Held.Count > 0)
        {
            lines.Add("");
            lines.Add($"not at all, with a spawn or an objective on it: {read.Held.Sum(held => held.Patch.Cells)} places on {read.Held.Count} patch(es).");
            lines.Add(Heading);
            lines.AddRange(read.Held.Select(held => $"{Line(held.Patch)}  {string.Join(", ", held.Labels)}"));
        }

        if (read.Built.Count > 0)
        {
            lines.Add("");
            lines.Add($"with blocks: {read.Built.Count} patch(es), the largest {Math.Min(BuiltShown, read.Built.Count)}, each with the fewest blocks a player places on the way.");
            lines.Add(Heading);
            lines.AddRange(read.Built.Take(BuiltShown).Select(Line));
        }

        if (read.Unreached.Concat(read.Held.Select(held => held.Patch)).Concat(read.Built.Take(BuiltShown)).Any(patch => patch.Reason is not null))
        {
            lines.Add("");
            lines.Add("  no-build-zone   no void the map opens to bridging joins it to ground a player gets to");
            lines.Add("  above-ceiling   its ground stands over the map's maxbuildheight, where no block is placed; a number beside it counts blocks placed below it or broken out of a face");
        }
        return string.Join("\n", lines);
    }

    private const string Heading = "  cells  floor  blocks  reason          box";

    private static string Line(GroundReach.Patch patch) =>
        $"  {patch.Cells,5}  {"y" + patch.Floor,5}  {patch.Blocks?.ToString() ?? "-",6}  {patch.Reason ?? "",-14}  "
        + $"x {patch.Bounds.MinX}..{patch.Bounds.LastX}, z {patch.Bounds.MinZ}..{patch.Bounds.LastZ}";
}
