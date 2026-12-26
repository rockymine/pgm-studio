using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>The worst height difference of each sampled cell to a neighbour, classed by climb.</summary>
public static class SlopeGrid
{
    /// <summary>The classes: walked, one block placed, two or more.</summary>
    public const int Walk = 0, ClimbOneBlock = 1, ClimbMoreBlocks = 2;

    /// <summary>One connected run of cells that take two blocks or more to climb, 8-connected over the sampled
    /// grid.</summary>
    public sealed record Run(int Cells, int MinX, int MinZ, int MaxX, int MaxZ);

    /// <summary>The grid, its tallies and its climb runs, largest first and capped at twenty.</summary>
    public sealed record Result(SampledCells Sampled, int?[] Classes, int Walked, int ClimbOne, int ClimbMore, IReadOnlyList<Run> ClimbRuns)
    {
        public int MinX => Sampled.First.X;

        public int MinZ => Sampled.First.Z;

        public int Every => Sampled.Every;

        public int Width => Sampled.Cells.Width;

        public int Height => Sampled.Cells.Depth;

        public int? At(int col, int row) => Classes[Sampled.Cells.IndexOf((col, row))];
    }

    /// <summary>The slope of every sampled cell, or null for a board without ground.</summary>
    public static Result? Build(IReadOnlyDictionary<Column, int> surface, int every)
    {
        if (surface.Count == 0) return null;
        var sampled = SampledCells.Of(surface, every);

        int? HeightAt(Column cell) => surface.TryGetValue(sampled.Block(cell), out var elevation) ? elevation : null;

        var classes = new int?[sampled.Cells.Area];
        int walked = 0, climbOne = 0, climbMore = 0;
        foreach (var cell in sampled.Cells.Cells())
        {
            if (HeightAt(cell) is not { } here) continue;

            var worst = 0;
            foreach (var beside in cell.Beside())
                if (HeightAt(beside) is { } neighbour)
                    worst = Math.Max(worst, Math.Abs(here - neighbour));

            var placed = Math.Min(Step.Blocks(worst), ClimbMoreBlocks);
            classes[sampled.Cells.IndexOf(cell)] = placed;
            switch (placed)
            {
                case Walk: walked++; break;
                case ClimbOneBlock: climbOne++; break;
                default: climbMore++; break;
            }
        }

        return new Result(sampled, classes, walked, climbOne, climbMore, ClimbRuns(sampled, classes));
    }

    private static List<Run> ClimbRuns(SampledCells sampled, int?[] classes) =>
        [.. Columns.Where(sampled.Cells, cell => classes[sampled.Cells.IndexOf(cell)] == ClimbMoreBlocks)
            .Components(Neighbours.Eight).OrderByDescending(part => part.Count).Take(20).Select(part =>
            {
                var (first, last) = (sampled.Block((part.Bounds.MinX, part.Bounds.MinZ)), sampled.Block((part.Bounds.LastX, part.Bounds.LastZ)));
                return new Run(part.Count, first.X, first.Z, last.X, last.Z);
            })];

    /// <summary>One string of class digits per row, space for void.</summary>
    public static IReadOnlyList<string> Rows(Result grid)
    {
        var rows = new List<string>(grid.Height);
        for (var row = 0; row < grid.Height; row++)
        {
            var line = new System.Text.StringBuilder(grid.Width);
            for (var col = 0; col < grid.Width; col++)
                line.Append(grid.At(col, row) is { } placed ? (char)('0' + placed) : ' ');
            rows.Add(line.ToString());
        }
        return rows;
    }

    /// <summary>The grid as text, houses and fluids printed over it where <paramref name="provenance"/> says one stands on the ground.</summary>
    public static string Render(Result grid, WorldProvenance provenance)
    {
        var text = new System.Text.StringBuilder();
        text.Append($"SLOPES  1 char = {grid.Every}x{grid.Every} blocks, the greatest height difference to a neighbour inside it  ")
            .Append(grid.Sampled.Extent);

        text.Append($"KEY  . walk (difference 0-{Step.MaxWalk})  ")
            .Append($": climb 1 block (difference {Step.OneBlockClimb})  ")
            .Append($"# climb 2 blocks or more (difference {Step.OneBlockClimb + 1}+)  H house or hall  ~ water or lava  space void\n");

        var standing = SampledCells.Standing(provenance);
        grid.Sampled.Write(text, [.. grid.Sampled.Cells.Cells().Select(cell => standing(grid.Sampled.Block(cell))
            ?? grid.Classes[grid.Sampled.Cells.IndexOf(cell)] switch
            {
                Walk => '.', ClimbOneBlock => ':', ClimbMoreBlocks => '#', _ => ' ',
            })]);

        var runLine = grid.ClimbRuns.Count == 0 ? "climb runs: 0"
            : $"climb runs: {grid.ClimbRuns.Count}, largest {grid.ClimbRuns[0].Cells} at "
              + $"x {grid.ClimbRuns[0].MinX}..{grid.ClimbRuns[0].MaxX} z {grid.ClimbRuns[0].MinZ}..{grid.ClimbRuns[0].MaxZ}";
        text.Append($"cells: {grid.Walked} walk, {grid.ClimbOne} climb 1 block, {grid.ClimbMore} climb 2 or more; {runLine}\n");
        return text.ToString();
    }
}
