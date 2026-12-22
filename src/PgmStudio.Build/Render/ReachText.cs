namespace PgmStudio.Build.Render;

/// <summary>The standing ground no player can get to, as lines of text.</summary>
public static class ReachText
{
    /// <summary>Every patch out of reach with its reason, or one line saying there is none.</summary>
    public static string Render(GroundReach.Result read, int? maxBuildHeight)
    {
        var lines = new List<string>
        {
            $"components {read.ComponentCount} · navigable {read.NavigableCount} columns"
            + $" · bridgeable {read.BridgeableCount}"
            + (maxBuildHeight is { } ceiling ? $" · build ceiling y{ceiling}" : " · no build ceiling stated"),
            "",
        };

        if (read.OutOfReach.Count == 0)
        {
            lines.Add("every patch of standing ground is either walked to from the main board, carries a spawn "
                      + "or an objective, or is opened to bridging by a build zone.");
            return string.Join("\n", lines);
        }

        lines.Add($"{read.OutOfReach.Count} patch(es) of standing ground no player can get to. None of this is "
                  + "a fault — scenery and a side observer island read exactly like this — but a shape stranded "
                  + "by accident reads like it too, and only the author can tell them apart.");
        lines.Add("");
        lines.Add("  cells  floor  reason          box");

        foreach (var patch in read.OutOfReach)
            lines.Add($"  {patch.Cells,5}  {"y" + patch.Floor,5}  {patch.Reason,-14}  "
                      + $"x {patch.MinX}..{patch.MaxX}, z {patch.MinZ}..{patch.MaxZ}");

        lines.Add("");
        lines.Add("  no-build-zone   nothing the map opens to bridging reaches it, and it is not walked to");
        lines.Add("  above-ceiling   its ground stands over the map's maxbuildheight and cannot be built up to");
        return string.Join("\n", lines);
    }

    /// <summary>The whole reading in one line.</summary>
    public static string Summary(GroundReach.Result read)
        => read.OutOfReach.Count == 0
            ? "reach: every patch reachable"
            : $"reach: {read.OutOfReach.Count} patch(es) out of reach, "
              + $"{read.OutOfReach.Sum(patch => patch.Cells)} column(s), largest at "
              + $"({read.OutOfReach[0].MinX}, {read.OutOfReach[0].MinZ})";
}
