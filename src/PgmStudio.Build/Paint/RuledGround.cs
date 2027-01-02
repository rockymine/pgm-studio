using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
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
/// <param name="Top">Its highest block that is full or painted.</param>
/// <param name="Open">Whether no full block lies on it, water aside.</param>
/// <param name="Courses">Its ground as far down as a rule reaches.</param>
/// <param name="Own">The courses made of the material a shape states for itself.</param>
/// <param name="Image">The image of the theme piece that painted it.</param>
/// <param name="Team">The team colour there, or -1.</param>
public readonly record struct RuledColumn(int Top, bool Open, CourseSet Courses, CourseSet Own = default, int Image = 0, int Team = -1)
{
    /// <summary>The courses <paramref name="rule"/> may lay: every one, or the run from an open top down to the first gap.</summary>
    public CourseSet For(PaintRule rule)
    {
        var free = rule.Outlined ? Courses : Courses.Except(Own);
        if (rule.Beside) return free;
        var last = Top;
        while (last > Top - rule.Depth && free.Contains(last)) last--;
        return Open && last < Top ? CourseSet.Span(last + 1, Top) : default;
    }
}

/// <summary>The ground the paint rules of a map lay on, one rule after the other.</summary>
public sealed class RuledGround
{
    private static readonly string[] Kinds = [.. PieceKinds.Paved.Except([PieceKinds.Path])];

    private static readonly string[] HallKinds = [.. Kinds.Append(PieceKinds.Enclosure).Distinct()];

    private readonly IReadOnlyDictionary<Column, RuledColumn> columns;
    private readonly MaskSurroundings around;
    private readonly IReadOnlyList<Frame> images;
    private readonly SmoothedGround smoothed;
    private readonly Lazy<Func<Column, EdgePlace>> edge;
    private readonly Dictionary<Column, int> slopes = [];
    private readonly Dictionary<Column, CourseSet> stood = [];
    private readonly ShapeCounts? counts;

    /// <summary>Takes the ground as its reader found it.</summary>
    /// <param name="columns">Every column of the ground.</param>
    /// <param name="around">What the masks look at.</param>
    /// <param name="images">The frame of each image.</param>
    /// <param name="edge">Where a column lies by its edge, or null for these columns.</param>
    /// <param name="counts">Counts each block from its shape, or null.</param>
    public RuledGround(IReadOnlyDictionary<Column, RuledColumn> columns, MaskSurroundings around, IReadOnlyList<Frame> images, Lazy<Func<Column, EdgePlace>>? edge = null,
        ShapeCounts? counts = null)
    {
        (this.columns, this.around, this.images, this.counts) = (columns, around, images, counts);
        this.edge = edge ?? new(() => new GroundEdge(Columns.Of(columns.Keys), around.SampleOf).At);
        smoothed = new SmoothedGround(columns.ToDictionary(column => column.Key, column => column.Value.Top + 1));
    }

    /// <summary>The ground of a site as it stands now, caves and water included and drawn objects left out.</summary>
    /// <param name="site">The site.</param>
    /// <param name="depth">How many courses of a column any rule reaches.</param>
    public static RuledGround Of(BuildSite site, int depth)
    {
        var teamAt = TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, site.Map.Intent);
        var columns = new Dictionary<Column, RuledColumn>(site.Terrain.SurfaceTop.Count);
        foreach (var cell in site.Terrain.SurfaceTop.Keys)
            if (ColumnOf(site, cell, depth) is { } column) columns[cell] = column with { Team = teamAt(cell.X, cell.Z) };
        return new RuledGround(columns, site.Around, site.Map.Options.Paint.Images, site.Edge, CountsOf(site));
    }

    /// <summary>The floor, roof or other parts of a hall, as far down as <paramref name="depth"/> reaches.</summary>
    /// <param name="site">The site.</param>
    /// <param name="hall">The hall's id and the names of the parts.</param>
    /// <param name="depth">How many courses of a column a rule reaches.</param>
    public static RuledGround Of(BuildSite site, (string Id, IReadOnlyList<string> Parts) hall, int depth)
    {
        var teamAt = TeamTerritory.DamageAt(site.Terrain.SurfaceTop.Keys, site.Map.Intent);
        var columns = new Dictionary<Column, RuledColumn>();
        foreach (var (cell, courses) in site.PlacesOf(hall.Id, hall.Parts))
        {
            var ground = courses;
            if (!ground.IsEmpty && ColumnOf(site, cell, depth, ground, ground.Highest + 1) is { } column)
                columns[cell] = column with { Team = teamAt(cell.X, cell.Z) };
        }
        return new RuledGround(columns, site.Around, site.Map.Options.Paint.Images, site.Edge, CountsOf(site));
    }

    private static ShapeCounts CountsOf(BuildSite site) =>
        new(site.Log, site.Ground.Shapes, site.Map.Options.Paint.Images, site.Around.SampleOf);

    private ShapeCount? CountOf(PaintRule rule, Column cell, int y) => rule.FromShape ? counts?.At(cell, y) : null;

    private MaskPosition PositionOf(PaintRule rule, Column cell, Column sample, int top, int slope, int y) =>
        new MaskPosition(cell, CountOf(rule, cell, y)?.Local ?? sample, top, Slope: slope, Around: around).At(y);

    /// <summary>The column a rule reads its noise at.</summary>
    public Column SampleFor(PaintRule rule, Column cell) =>
        CountOf(rule, cell, columns.GetValueOrDefault(cell).Top)?.Local ?? around.SampleOf(cell.X, cell.Z);

    /// <summary>The blocks <paramref name="rule"/> lays by the image they lie on, decided before one of them is laid.</summary>
    public ILookup<int, LaidBlock> Laid(PaintRule rule)
    {
        if (rule.Pattern is { } pattern) return Patterned(rule, pattern);
        var laid = new List<(int Image, LaidBlock Block)>();
        var masksOn = Opened(rule);
        foreach (var (cell, column, courses) in rule.Grows ? OpenTo(rule) : columns.Select(column => (column.Key, column.Value, column.Value.For(rule))))
        {
            if (courses.IsEmpty) continue;
            var (sample, slope, kept) = (around.SampleOf(cell.X, cell.Z), SlopeAt(cell, column.Top), default(CourseSet));
            var masks = masksOn(cell, ImageOf(rule, cell, column.Image));
            foreach (var y in courses.Courses())
            {
                var position = PositionOf(rule, cell, sample, column.Top, slope, y);
                if (Mask.AllHold(masks, in position)) kept = kept.With(y);
            }
            foreach (var (floor, top) in kept.Runs())
                for (var y = floor; y <= top; y++) laid.Add((ImageOf(rule, cell), Block(rule, cell, y, column.Top, floor)));
        }
        if (rule.PatchFloor > 1)
        {
            var kept = LargePatches(laid.Select(entry => new Column(entry.Block.X, entry.Block.Z)), rule.PatchFloor);
            laid.RemoveAll(entry => !kept.Contains((entry.Block.X, entry.Block.Z)));
        }
        return laid.ToLookup(entry => entry.Image, entry => entry.Block);
    }

    private ILookup<int, LaidBlock> Patterned(PaintRule rule, WallPattern pattern)
    {
        var pieces = new Dictionary<(string Shape, int Image), (Column Start, Dictionary<Column, PatternColumn> Columns)>();
        var masksOn = Opened(rule);
        foreach (var (cell, column) in columns.OrderBy(column => column.Key.X).ThenBy(column => column.Key.Z))
        {
            var courses = column.For(rule);
            if (courses.IsEmpty) continue;
            var count = counts?.At(cell, column.Top);
            var image = count?.Image ?? column.Image;
            var (unit, start) = rule.FromShape && count is { } own ? (own.Shape, own.Start) : ("", default(Column));
            var (sample, slope, takes) = (around.SampleOf(cell.X, cell.Z), SlopeAt(cell, column.Top), default(CourseSet));
            var masks = masksOn(cell, ImageOf(rule, cell, column.Image));
            foreach (var y in courses.Courses())
            {
                var position = PositionOf(rule, cell, sample, column.Top, slope, y);
                if (Mask.AllHold(masks, in position)) takes = takes.With(y);
            }
            if (!pieces.TryGetValue((unit, image), out var piece)) pieces[(unit, image)] = piece = (start, []);
            piece.Columns[images[image].Inverse().ToMap(cell)] = new PatternColumn(cell, courses, takes);
        }
        var laid = new Dictionary<(int X, int Y, int Z), (int Image, LaidBlock Block)>();
        foreach (var ((_, image), (start, drawn)) in pieces.OrderBy(piece => piece.Key.Image).ThenBy(piece => piece.Key.Shape, StringComparer.Ordinal))
            foreach (var block in WallPatterns.Of(pattern, drawn, start, images[image].Turn, pattern.Cut ? (cell, y, side) => FreeToward(rule, cell, y, side) : OpenToward))
                laid[(block.X, block.Y, block.Z)] = (ImageOf(rule, new Column(block.X, block.Z)), block);
        return laid.Values.ToLookup(entry => entry.Image, entry => entry.Block);
    }

    private bool OpenToward(Column cell, int y, (int X, int Z) side)
    {
        var beside = cell.Shifted(side.X, side.Z);
        return !BlockRead.Of(around.World, beside.X, y, beside.Z).Is(BlockTag.Full);
    }

    private bool FreeToward(PaintRule rule, Column cell, int y, (int X, int Z) side)
    {
        var beside = cell.Shifted(side.X, side.Z);
        return OpenToward(cell, y, side)
            && (BlockRead.Of(around.World, beside.X, y, beside.Z).IsAir || !(columns.TryGetValue(beside, out var ground) && ground.For(rule).Contains(y)));
    }

    private IEnumerable<(Column Cell, RuledColumn Column, CourseSet Courses)> OpenTo(PaintRule rule)
    {
        var outlined = rule.Masks.OfType<CellsMask>().FirstOrDefault()?.Cells;
        foreach (var cell in outlined ?? around.Record!.Every.Select(held => held.Cell).Distinct().SelectMany(cell => cell.Beside().Prepend(cell)).Distinct())
        {
            var own = StoodIn(cell);
            var touched = own.Up().Union(own.Down());
            foreach (var beside in cell.Beside()) touched = touched.Union(StoodIn(beside));
            var open = touched.Except(own).Except(CourseSet.Span(0, 0));
            if (!open.IsEmpty) yield return (cell, columns.TryGetValue(cell, out var column) ? column : new RuledColumn(own.Highest, true, default, Image: ImageAt(cell)), open);
        }
    }

    private int ImageAt(Column cell) => around.Record!.StackAt(cell.X, cell.Z).Select(held => held.Piece.Image).LastOrDefault();

    private CourseSet StoodIn(Column cell)
    {
        if (stood.TryGetValue(cell, out var known)) return known;
        var stands = default(CourseSet);
        var highest = around.Record!.StackAt(cell.X, cell.Z).Select(held => held.Courses.Highest).DefaultIfEmpty(-1).Max();
        for (var y = 0; y <= highest; y++)
            if (!BlockRead.Of(around.World, cell.X, y, cell.Z).IsAir) stands = stands.With(y);
        return stood[cell] = stands;
    }

    /// <summary>Reads a column again for the next rule, after a block was laid in it.</summary>
    public void Changed(Column cell) => stood.Remove(cell);

    /// <summary>The columns that have ground.</summary>
    public IEnumerable<Column> Cells => columns.Keys;

    /// <summary>The columns where the masks of <paramref name="rule"/> hold at a course it reaches, covered or not.</summary>
    public IReadOnlyList<Column> Taking(PaintRule rule)
    {
        var taking = new List<Column>();
        var masksOn = Opened(rule);
        foreach (var (cell, column) in columns)
        {
            var reached = rule.Beside ? column.Courses
                : column.Courses.Intersect(CourseSet.Span(Math.Max(0, column.Top - rule.Depth) + 1, column.Top));
            var (sample, slope) = (around.SampleOf(cell.X, cell.Z), SlopeAt(cell, column.Top));
            var masks = masksOn(cell, ImageOf(rule, cell, column.Image));
            foreach (var y in reached.Courses())
            {
                var position = PositionOf(rule, cell, sample, column.Top, slope, y);
                if (!Mask.AllHold(masks, in position)) continue;
                taking.Add(cell);
                break;
            }
        }
        if (rule.PatchFloor <= 1) return taking;
        var kept = LargePatches(taking, rule.PatchFloor);
        return [.. taking.Where(cell => kept.Contains((cell.X, cell.Z)))];
    }

    private static Columns LargePatches(IEnumerable<Column> cells, int floor) =>
        Columns.Of(cells).Components().Where(patch => patch.Count >= floor).Aggregate(Columns.Empty, (all, patch) => all.Union(patch));

    /// <summary>What a rule asks for by image: the blocks it lays, and the drawn top beside them or under water.</summary>
    /// <param name="rule">A rule with an outline.</param>
    /// <param name="laid">What <see cref="Laid"/> answered for it.</param>
    /// <param name="surface">The first air over every column of the drawn ground.</param>
    public ILookup<int, LaidBlock> Wanted(PaintRule rule, ILookup<int, LaidBlock> laid, IReadOnlyDictionary<Column, int> surface)
    {
        var wanted = laid.SelectMany(image => image.Select(block => (Image: image.Key, Block: block))).ToList();
        if (!rule.Beside)
        {
            var held = wanted.Where(entry => !Blocks.Is(BlockRead.Of(around.World, entry.Block.X, entry.Block.Y + 1, entry.Block.Z).Id, BlockTag.Liquid))
                .Select(entry => new Column(entry.Block.X, entry.Block.Z)).ToHashSet();
            List<Mask> masks = [.. rule.Masks.Where(mask => mask.Sought is null)];
            foreach (var cell in rule.Areas.SelectMany(area => area.Ground).Distinct().Where(cell => !held.Contains(cell)))
                if (surface.TryGetValue(cell, out var over) && over > 1
                    && Mask.AllHold(masks, PositionOf(rule, cell, around.SampleOf(cell.X, cell.Z), over - 1, SlopeAt(cell, over - 1), over - 1)))
                    wanted.Add((ImageOf(rule, cell), Block(rule, cell, over - 1, over - 1, over - 1)));
        }
        return wanted.ToLookup(entry => entry.Image, entry => entry.Block);
    }

    private int ImageOf(PaintRule rule, Column cell) => ImageOf(rule, cell, columns.GetValueOrDefault(cell).Image);

    private static int ImageOf(PaintRule rule, Column cell, int painted) => (rule.Label is null ? null : rule.ImageOf(cell)) ?? painted;

    private Func<Column, int, IReadOnlyList<Mask>> Opened(PaintRule rule)
    {
        var opened = new Dictionary<Turn, IReadOnlyList<Mask>>();
        var sided = rule.Masks.Any(mask => mask is BesideMask);
        return (cell, image) =>
        {
            var turn = sided ? Facing.Of(around, images, cell, image) : Turn.None;
            return opened.TryGetValue(turn, out var masks) ? masks : opened[turn] = Mask.ForTurn(rule.Masks, turn, around);
        };
    }

    private LaidBlock Block(PaintRule rule, Column cell, int y, int top, int floor)
    {
        var column = columns.GetValueOrDefault(cell, new RuledColumn(top, true, default));
        var count = CountOf(rule, cell, y);
        var place = count is { } own ? counts!.PlaceOf(own) : edge.Value(cell);
        var sample = around.SampleOf(cell.X, cell.Z);
        var (id, data) = rule.Material!.Resolve(new MaterialContext(cell.X, y, cell.Z, true, Math.Max(0, top - y), column.Team, place.Arc, y - floor,
                place.Turn, place.Run, place.Inset, SlopeAt(cell, top))
            { Sample = count?.Local ?? sample, Stands = sample, Ground = smoothed, Turn = count?.Turn ?? images[ImageOf(rule, cell)].Turn });
        return new LaidBlock(cell.X, y, cell.Z, id, data);
    }

    private static RuledColumn? ColumnOf(BuildSite site, Column cell, int depth)
    {
        return site.Terrain.Ground.TryGetValue(cell, out var over) ? ColumnOf(site, cell, depth, GroundAt(site.Log, cell), over) : null;
    }

    /// <summary>The courses of a column the ground holds, a drawn object left out.</summary>
    public static CourseSet GroundAt(WorldProvenance log, Column cell) => Held(log, cell, Kinds);

    /// <summary>A column's ground with what a hall laid of its own, such as a tread.</summary>
    internal static CourseSet HallGroundAt(WorldProvenance log, Column cell) => Held(log, cell, HallKinds);

    private static CourseSet Held(WorldProvenance log, Column cell, string[] kinds) =>
        log.StackAt(cell.X, cell.Z).Where(held => Array.IndexOf(kinds, held.Piece.Kind) >= 0)
            .Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses));

    private static RuledColumn? ColumnOf(BuildSite site, Column cell, int depth, CourseSet ground, int over)
    {
        BlockRead At(int y) => BlockRead.Of(site.World, cell.X, y, cell.Z);
        PieceId? PaintAt(int y) => PaintOf(site.Log, cell, y);
        bool Stands(int y) => Shows(site.World, site.Log, cell, y);
        if (TopOf(site.World, site.Log, cell, ground, over) is not { } top) return null;

        var (courses, own) = (default(CourseSet), default(CourseSet));
        for (var y = top; y > Math.Max(0, top - depth); y--)
        {
            if (!ground.Contains(y) || !Stands(y) || At(y).Id == Blocks.Bedrock) continue;
            courses = courses.With(y);
            if (PaintAt(y) is { } paint && TerrainThemeScope.IsMaterialName(paint.Unit)) own = own.With(y);
        }
        var image = ground.Intersect(CourseSet.Span(1, top)).Courses().Reverse().Select(PaintAt).FirstOrDefault(paint => paint is not null)?.Image ?? 0;
        return new RuledColumn(top, top + 1 >= VoxelWorld.MaxHeight || !At(top + 1).Is(BlockTag.Full), courses, own, image);
    }

    /// <summary>The top course of a column's ground, or null where it has none.</summary>
    /// <param name="world">The world the ground stands in.</param>
    /// <param name="log">The log as it stands.</param>
    /// <param name="cell">The column.</param>
    /// <param name="ground">The courses the ground holds there.</param>
    /// <param name="over">The first course the ground may not reach.</param>
    public static int? TopOf(IBlockSource world, WorldProvenance log, Column cell, CourseSet ground, int over = VoxelWorld.MaxHeight)
    {
        if (ground.IsEmpty) return null;
        var top = Math.Min(ground.Highest, over - 1);
        while (top > 0 && !(ground.Contains(top) && Shows(world, log, cell, top))) top--;
        return top < 1 || BlockRead.Of(world, cell.X, top, cell.Z).Id == Blocks.Bedrock ? null : top;
    }

    private static PieceId? PaintOf(WorldProvenance log, Column cell, int y) =>
        log.BlockAt(cell.X, y, cell.Z)?.Coloured?.Piece is { Kind: PieceKinds.Paint or PieceKinds.Path } paint ? paint : null;

    private static bool Shows(IBlockSource world, WorldProvenance log, Column cell, int y) =>
        BlockRead.Of(world, cell.X, y, cell.Z) is { IsAir: false } block && !block.Is(BlockTag.Liquid) && (block.Is(BlockTag.Full) || PaintOf(log, cell, y) is not null);

    private int SlopeAt(Column cell, int top)
    {
        if (slopes.TryGetValue(cell, out var known)) return known;
        return slopes[cell] = TerrainProfile.LedgeSlope((dx, dz) =>
            columns.TryGetValue(cell.Shifted(dx, dz), out var beside) && beside.Open ? beside.Top : top);
    }
}
