using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>The top of the ground in one column, as a paint rule meets it.</summary>
/// <param name="Top">Its highest full block.</param>
/// <param name="Open">Whether no full block lies on it, water aside.</param>
/// <param name="Courses">The courses a rule may lay.</param>
/// <param name="Image">The image of the theme piece that painted it.</param>
/// <param name="Team">The team colour there, or -1.</param>
public readonly record struct RuledColumn(int Top, bool Open, CourseSet Courses, int Image = 0, int Team = -1);

/// <summary>The ground the paint rules of a map lay on, one rule after the other.</summary>
public sealed class RuledGround
{
    private static readonly string[] Kinds = [.. PieceKinds.Paved.Except([PieceKinds.Stroke])];

    private readonly IReadOnlyDictionary<Column, RuledColumn> columns;
    private readonly MaskSurroundings around;
    private readonly IReadOnlyList<Frame> images;
    private readonly SmoothedGround smoothed;
    private readonly Dictionary<Column, int> slopes = [];

    /// <summary>Takes the ground as its reader found it.</summary>
    /// <param name="columns">Every column of the ground.</param>
    /// <param name="around">What the masks look at.</param>
    /// <param name="images">The frame of each image.</param>
    public RuledGround(IReadOnlyDictionary<Column, RuledColumn> columns, MaskSurroundings around, IReadOnlyList<Frame> images)
    {
        (this.columns, this.around, this.images) = (columns, around, images);
        smoothed = new SmoothedGround(columns.ToDictionary(column => column.Key, column => column.Value.Top + 1));
    }

    /// <summary>The ground of a site as it stands now, caves and water included.</summary>
    /// <param name="site">The site.</param>
    /// <param name="depth">How many courses of a column any rule reaches.</param>
    public static RuledGround Of(BuildSite site, int depth)
    {
        var teamAt = TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, site.Map.Intent);
        var columns = new Dictionary<Column, RuledColumn>(site.Terrain.SurfaceTop.Count);
        foreach (var cell in site.Terrain.SurfaceTop.Keys)
            if (ColumnOf(site, cell, depth) is { } column) columns[cell] = column with { Team = teamAt(cell.X, cell.Z) };
        return new RuledGround(columns, site.Around, site.Map.Options.Paint.Images);
    }

    /// <summary>The blocks <paramref name="rule"/> lays by the image they lie on, decided before one of them is laid.</summary>
    public ILookup<int, LaidBlock> Laid(PaintRule rule)
    {
        var laid = new List<(int Image, LaidBlock Block)>();
        foreach (var (cell, column) in columns)
        {
            if (!column.Open) continue;
            var (sample, slope) = (around.SampleOf(cell.X, cell.Z), SlopeAt(cell, column.Top));
            foreach (var y in column.Courses.Courses())
            {
                var position = new MaskPosition(cell, sample, column.Top, Slope: slope, Around: around).At(y);
                if (!Mask.AllHold(rule.Masks, in position)) continue;
                var (id, data) = rule.Material.Resolve(new BucketContext(cell.X, y, cell.Z, TerrainBucket.Surface, column.Top - y, column.Team, SlopeDegrees: slope)
                    { Sample = sample, Ground = smoothed, Turn = images[column.Image].Turn });
                laid.Add((column.Image, new LaidBlock(cell.X, y, cell.Z, id, data)));
            }
        }
        return laid.ToLookup(entry => entry.Image, entry => entry.Block);
    }

    private static RuledColumn? ColumnOf(BuildSite site, Column cell, int depth)
    {
        var ground = site.Log.StackAt(cell.X, cell.Z).Where(held => Array.IndexOf(Kinds, held.Piece.Kind) >= 0)
            .Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses));
        bool Full(int y) => BlockRead.Of(site.World, cell.X, y, cell.Z) is var block && block.Is(BlockTag.Full);
        bool Bedrock(int y) => BlockRead.Of(site.World, cell.X, y, cell.Z).Id == Blocks.Bedrock;
        if (ground.IsEmpty) return null;
        var top = ground.Highest;
        while (top > 0 && !(ground.Contains(top) && Full(top))) top--;
        if (top < 1 || Bedrock(top)) return null;

        var (courses, image) = (default(CourseSet), (int?)null);
        foreach (var y in ground.Intersect(CourseSet.Span(1, top)).Courses().Reverse())
        {
            if (site.Log.BlockAt(cell.X, y, cell.Z)?.Coloured?.Piece is { Kind: PieceKinds.Paint } painted)
            {
                image ??= painted.Image;
                if (TerrainThemeScope.IsMaterialName(painted.Unit)) continue;
            }
            if (y > top - depth && Full(y) && !Bedrock(y)) courses = courses.With(y);
            if (y <= top - depth && image is not null) break;
        }
        return new RuledColumn(top, top + 1 >= VoxelWorld.MaxHeight || !Full(top + 1), courses, image ?? 0);
    }

    private int SlopeAt(Column cell, int top)
    {
        if (slopes.TryGetValue(cell, out var known)) return known;
        return slopes[cell] = TerrainProfile.LedgeSlope((dx, dz) =>
            columns.TryGetValue(cell.Shifted(dx, dz), out var beside) && beside.Open ? beside.Top : top);
    }
}
