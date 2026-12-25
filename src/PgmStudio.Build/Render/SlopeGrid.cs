using PgmStudio.Minecraft.Movement;
using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>
/// The board's relief as a grid of steps: for each sampled cell, the worst height difference to a sampled
/// neighbour, classed by the same tiers a walk is priced in. A cliff reads as a line of barrier cells, a ramp
/// as a band of walked ones crossing it, and an overdone relief as a page of barrier.
///
/// <para>The grid samples one block per <c>every</c>x<c>every</c> cell, its top-left corner — the same corner
/// <see cref="HeightmapText"/> samples — so a lip that never touches a sampled corner does not show. That is
/// the cost of <c>every</c>, not a fault of the reading.</para>
/// </summary>
public static class SlopeGrid
{
    /// <summary>One connected run of barrier cells, 8-connected over the sampled grid.</summary>
    public sealed record Face(int Cells, int MinX, int MinZ, int MaxX, int MaxZ);

    /// <summary>The grid, its tallies and its faces, largest first and capped at twenty.</summary>
    public sealed record Result(SampledCells Sampled, StepKind?[] Classes, int Walked, int Scrambled, int Barrier, IReadOnlyList<Face> Faces)
    {
        public int MinX => Sampled.First.X;

        public int MinZ => Sampled.First.Z;

        public int Every => Sampled.Every;

        public int Width => Sampled.Cells.Width;

        public int Height => Sampled.Cells.Depth;

        public StepKind? At(int col, int row) => Classes[Sampled.Cells.IndexOf((col, row))];
    }

    /// <summary>The slope of every sampled cell, or null for a board without ground.</summary>
    public static Result? Build(IReadOnlyDictionary<Column, int> surface, int every)
    {
        if (surface.Count == 0) return null;
        var sampled = SampledCells.Of(surface, every);

        int? HeightAt(Column cell) => surface.TryGetValue(sampled.Block(cell), out var elevation) ? elevation : null;

        var classes = new StepKind?[sampled.Cells.Area];
        int walked = 0, scrambled = 0, barrier = 0;
        foreach (var cell in sampled.Cells.Cells())
        {
            if (HeightAt(cell) is not { } here) continue;

            var worst = 0;
            foreach (var beside in cell.Beside())
                if (HeightAt(beside) is { } neighbour)
                    worst = Math.Max(worst, Math.Abs(here - neighbour));

            var stepClass = Step.KindOf(worst);
            classes[sampled.Cells.IndexOf(cell)] = stepClass;
            switch (stepClass)
            {
                case StepKind.Walk: walked++; break;
                case StepKind.Climb: scrambled++; break;
                default: barrier++; break;
            }
        }

        return new Result(sampled, classes, walked, scrambled, barrier, Faces(sampled, classes));
    }

    private static List<Face> Faces(SampledCells sampled, StepKind?[] classes) =>
        [.. Columns.Where(sampled.Cells, cell => classes[sampled.Cells.IndexOf(cell)] == StepKind.Wall)
            .Components(Neighbours.Eight).OrderByDescending(part => part.Count).Take(20).Select(part =>
            {
                var (first, last) = (sampled.Block((part.Bounds.MinX, part.Bounds.MinZ)), sampled.Block((part.Bounds.LastX, part.Bounds.LastZ)));
                return new Face(part.Count, first.X, first.Z, last.X, last.Z);
            })];

    /// <summary>One digit string per row — <c>0</c> walked, <c>1</c> scrambled, <c>2</c> barrier, space void —
    /// the convention <c>CoverageDto.Rows</c> already answers a class grid in.</summary>
    public static IReadOnlyList<string> Rows(Result grid)
    {
        var rows = new List<string>(grid.Height);
        for (var row = 0; row < grid.Height; row++)
        {
            var line = new System.Text.StringBuilder(grid.Width);
            for (var col = 0; col < grid.Width; col++)
                line.Append(grid.At(col, row) switch
                {
                    StepKind.Walk => '0', StepKind.Climb => '1', StepKind.Wall => '2', _ => ' ',
                });
            rows.Add(line.ToString());
        }
        return rows;
    }

    /// <summary>The grid as text, houses and fluids printed over it where <paramref name="provenance"/> says one stands on the ground.</summary>
    public static string Render(Result grid, WorldProvenance provenance)
    {
        var text = new System.Text.StringBuilder();
        text.Append($"SLOPES  1 char = {grid.Every}x{grid.Every} blocks, the worst step to a neighbour inside it  ")
            .Append(grid.Sampled.Extent);

        static string Range(int lowInclusive, int highInclusive) =>
            lowInclusive == highInclusive ? lowInclusive.ToString() : $"{lowInclusive}-{highInclusive}";
        text.Append($"KEY  . walked (rise 0-{Step.MaxWalk})  ")
            .Append($": scrambled with a block (rise {Range(Step.MaxWalk + 1, Step.MaxClimb)})  ")
            .Append($"# barrier (rise {Step.MaxClimb + 1}+)  H house or hall  ~ water or lava  space void\n");

        var standing = SampledCells.Standing(provenance);
        grid.Sampled.Write(text, [.. grid.Sampled.Cells.Cells().Select(cell => standing(grid.Sampled.Block(cell))
            ?? grid.Classes[grid.Sampled.Cells.IndexOf(cell)] switch
            {
                StepKind.Walk => '.', StepKind.Climb => ':', StepKind.Wall => '#', _ => ' ',
            })]);

        var faceLine = grid.Faces.Count == 0 ? "faces: 0"
            : $"faces: {grid.Faces.Count}, largest {grid.Faces[0].Cells} at "
              + $"x {grid.Faces[0].MinX}..{grid.Faces[0].MaxX} z {grid.Faces[0].MinZ}..{grid.Faces[0].MaxZ}";
        text.Append($"cells: {grid.Walked} walked, {grid.Scrambled} scrambled, {grid.Barrier} barrier; {faceLine}\n");
        return text.ToString();
    }
}
