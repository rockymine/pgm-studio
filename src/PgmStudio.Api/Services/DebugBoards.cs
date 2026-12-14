using PgmStudio.Api.Endpoints;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Geom.Render;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Render;

namespace PgmStudio.Api.Services;

/// <summary>
/// A built world as a <see cref="DebugBoard"/>: the terrain's top of every column as height, the columns with
/// a block over a player's head as roofed, and the map's spawns, goals, wool rooms and apply regions as
/// regions over it. Every box comes from <see cref="TopDownRender.Overlays"/>, which reads a region through
/// <c>RegionBoxes</c>, so no coordinate here is converted by hand.
/// </summary>
internal static class DebugBoards
{
    public static DebugBoard Of(BuiltRead read)
    {
        var surface = read.Built.Surface;
        var board = new DebugBoard
        {
            Heights = surface,
            Covered = CoveredColumns(read),
            Title = read.Name,
        };

        if (read.Map is null) return board;
        foreach (var overlay in TopDownRender.Overlays(read.Map))
        {
            var kind = overlay.Label.Split(' ')[0];
            var color = kind == "apply" ? DebugColors.BuildZone : $"#{overlay.PackedRgb:x6}";
            var label = kind switch { "apply" => "region", "core" => "core", _ => overlay.Label };
            board.Region(overlay.Box.Footprint, label, color, filled: overlay.Filled);
        }

        return board;
    }

    /// <summary>The columns with a solid block at or over the head of someone standing on the terrain: a roof, a
    /// canopy or an upper storey. A column's standing block is its terrain top, so the first block over it
    /// that counts is two courses up.</summary>
    private static HashSet<(int X, int Z)> CoveredColumns(BuiltRead read)
    {
        var covered = new HashSet<(int X, int Z)>();
        var surface = read.Built.Surface;
        foreach (var (x, z, runs) in WorldColumns.Of(read.Built.World))
            if (surface.TryGetValue((x, z), out var top) && runs.Any(run => run.YBottom >= top + 2))
                covered.Add((x, z));
        return covered;
    }

    /// <summary>Draws the walk between two stated places as a route with its length in blocks; nothing where
    /// either end is not stated or no walk joins them. Roofed stretches are the columns the board marks
    /// covered.</summary>
    public static void AddWalk(DebugBoard board, BuiltRead read, string? from, string? to, string? team)
    {
        if (from is null || to is null) return;
        var shared = WalkReads.Ground(read);
        var ground = WorldWalk.For(shared, read.Doc, WalkReads.Team(team, read));
        if (WalkReads.Seat(from, shared) is not { } start || WalkReads.Seat(to, shared) is not { } end) return;
        if (Walk.Between(start, end, ground, WalkAim.Reach) is not { } path) return;

        var blocks = path.Cells.ToList();
        board.Path(blocks, $"walk, {path.Cost.Distance} blocks", DebugColors.Attack, roofed: [.. blocks.Select(cell => board.Covered.Contains(cell))]);
        board.Mark(start.X, start.Z, "from", DebugColors.Spawn);
        board.Mark(end.X, end.Z, "to", DebugColors.Monument, DebugMarkShape.Square);
    }
}
