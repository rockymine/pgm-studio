using PgmStudio.Build.Change;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What the ground decides of one copy of a fluid: which columns it takes, how high it stands and where its bank lies.</summary>
public sealed class FluidSite
{
    private static readonly FluidProp Plain = new();

    private readonly BuildSite site;
    private readonly DressingContext context;
    private readonly FluidProp fluid;
    private readonly Frame carry;
    private readonly IReadOnlyList<Frame> others;
    private readonly IReadOnlyDictionary<Column, int> depths;
    private readonly IReadOnlyDictionary<Column, int> ground;

    private FluidSite(BuildSite site, DressingContext context, Piece piece, FluidProp fluid)
    {
        (this.site, this.fluid, this.context) = (site, fluid, context);
        Frame Carry(Piece copy) => fluid.ToFrame().Inverse().Then(copy.Placement.Frame);
        carry = Carry(piece);
        others = [.. site.Map.Pieces.Where(copy => copy.Id.Identity == piece.Id.Identity && copy.Id != piece.Id).Select(Carry)];
        depths = Drawn(fluid);
        ground = context.GroundFor(fluid);
    }

    /// <summary>What a drawn fluid is built from here, or null where it finds no column.</summary>
    public static FluidSettings? Of(BuildSite site, Piece piece, FluidProp fluid)
    {
        var here = new FluidSite(site, site.Dressing.Context, piece, fluid);
        var (columns, dry) = here.Water();
        if (columns.Count == 0 && dry.Count == 0) return null;
        var shore = here.Shore(fluid.Shape == FluidShape.Basin ? here.BankOf(columns, (x, z) => (x, z)) : fluid.Shape == FluidShape.Pool
            ? FluidBed.PoolShoreCells(fluid.Ring, fluid.Shore, fluid.Edge, fluid.ShoreWander, fluid.Seed)
            : FluidBed.ShoreCells(fluid.Points, fluid.Radius, fluid.Form, fluid.Shore, fluid.Edge, fluid.ShoreWander, fluid.Seed, fluid.Ends));
        var (drawn, frame) = (fluid.ToFrame(), piece.Placement.Frame);
        return new FluidSettings([new FluidBody([.. columns.Select(column => column with { At = drawn.ToLocal(column.At) })], [.. shore.Select(at => at with { At = drawn.ToLocal(at.At) })], fluid.Bank)], fluid.FluidBlock,
            (x, z) => frame.ToMap((x, z)) is var at ? site.Around.SampleOf(at.X, at.Z) : default, [], dry)
        {
            Bared = [.. here.Bared(columns.Where(column => fluid.Bank is null || column.Bed is null), here.carry.ToMap, drawn.ToLocal)],
            Ruled = [.. here.Ruled(columns, drawn.ToLocal)],
        };
    }

    /// <summary>The map columns one copy of a drawn fluid fills, read ahead of its placing.</summary>
    public static IEnumerable<Column> Wet(BuildSite site, DressingContext context, Piece piece, FluidProp fluid)
    {
        var here = new FluidSite(site, context, piece, fluid);
        return here.Water().Columns.Where(column => column.Floor <= column.Line).Select(column => here.carry.ToMap(column.At));
    }

    /// <summary>What the water of the modifier stack is built from, a body for each bed.</summary>
    public static FluidSettings Of(BuildSite site, Piece piece, StackedWater water)
    {
        var here = new FluidSite(site, site.Dressing.Context, piece, Plain);
        var taken = new HashSet<Column>();
        var bodies = new List<FluidBody>();
        foreach (var body in water.Columns.GroupBy(column => water.Beds?.ContainsKey(column.Value.Body) == true ? column.Value.Body : null).OrderBy(body => body.Key, StringComparer.Ordinal))
        {
            var columns = here.Flooded(body.Select(column => column.Key).Order(), at => water.Columns[at].Surface - 1);
            taken.UnionWith(columns.Select(column => column.At));
            var shore = here.Shore(here.BankOf(columns, site.Around.SampleOf).Where(at => !taken.Contains(at)));
            taken.UnionWith(shore.Select(at => at.At));
            bodies.Add(new FluidBody(columns, shore, body.Key is { } named ? water.Beds![named] : null));
        }
        return new FluidSettings(bodies, Plain.FluidBlock, site.Around.SampleOf, here.Falls(water, bodies), [])
        {
            Bared = [.. here.Bared(bodies.SelectMany(body => body.Columns.Where(column => body.Bank is null || column.Bed is null)),
                column => column, column => column)],
        };
    }

    private static IReadOnlyDictionary<Column, int> Drawn(FluidProp fluid) => fluid switch
    {
        { Shape: FluidShape.Basin } => FluidBed.BasinCells(fluid.Ring, fluid.Edge, fluid.Seed).ToDictionary(at => at, _ => 0),
        { Radius: <= 0 } or { Shape: FluidShape.Channel, Points.Count: < 2 } => new Dictionary<Column, int>(),
        { Shape: FluidShape.Pool } => Depths(FluidBed.PoolCells(fluid.Ring, fluid.Radius, fluid.Depth, fluid.Edge, fluid.Seed)),
        _ => Depths(FluidBed.Cells(fluid.Points, fluid.Radius, fluid.Depth, fluid.Form, fluid.Edge, fluid.Seed, fluid.Ends)),
    };

    private static Dictionary<Column, int> Depths(IEnumerable<BedCell> cells) => cells.ToDictionary(cell => new Column(cell.X, cell.Z), cell => cell.Depth);

    private (IReadOnlyList<FluidColumn> Columns, IReadOnlyList<Column> Dry) Dug()
    {
        var bed = depths.Select(cell => (At: cell.Key, Depth: cell.Value, Ground: GroundAt(cell.Key, least: 1))).ToList();
        var line = LineOver([.. bed.Where(cell => cell.Ground is not null).Select(cell => (cell.At, cell.Ground!.Value))]);

        var (columns, dry) = (new List<FluidColumn>(), new List<Column>());
        foreach (var (at, depth, over) in bed)
        {
            if (over is not { } top) continue;
            var (level, map) = (line(at), carry.ToMap(at));
            var kept = !context.OpenToFluid(map.X, map.Z) && context.KeptClearAt(map.X, map.Z) != KeepOut.Piece;
            if (kept && !Pours(map, top, level)) dry.Add(map);
            else columns.Add(new FluidColumn(at, top, level, kept ? null : Math.Max(0, level - depth)));
        }
        return (columns, dry);
    }

    private Func<Column, int> LineOver(IReadOnlyList<(Column At, int Ground)> bed)
    {
        if (fluid.Level is { } stated) return _ => (int)Math.Floor(stated);
        if (bed.Count == 0) return _ => 0;
        if (fluid.Shape == FluidShape.Pool)
        {
            var lowest = bed.Min(cell => cell.Ground);
            return _ => lowest;
        }

        var centreline = Centreline.Of(fluid.Points);
        int StationOf(Column at) => (int)Math.Round(Polyline.Nearest(centreline, at.Centre[0], at.Centre[1]).Arc);
        var lows = bed.GroupBy(cell => StationOf(cell.At)).ToDictionary(station => station.Key, station => (double)station.Min(cell => cell.Ground));
        var stations = Enumerable.Range(0, lows.Keys.Max() + 1).Select(station => lows.GetValueOrDefault(station, double.PositiveInfinity)).ToList();
        var lines = Reaches.Floors([.. Reaches.Low(stations, null).Select((low, station) => ((double)station, low))], below: 0, water: 0, context.Symmetry.RunsBack(fluid.Points));
        return at => (int)lines[StationOf(at)];
    }

    private IEnumerable<LaidBlock> Ruled(IReadOnlyList<FluidColumn> columns, Func<Column, Column> toBody)
    {
        var rules = site.WaterRules.Where(rule => rule.Water == fluid.Id).ToList();
        if (rules.Count == 0) yield break;
        var dug = columns.Where(column => column.Bed is >= 1 && column.Bed <= column.Ground)
            .ToDictionary(column => carry.ToMap(column.At));
        foreach (var (at, column) in dug)
        {
            var (bed, sample) = (column.Bed!.Value, site.Around.SampleOf(at.X, at.Z));
            var slope = TerrainProfile.LedgeSlope((dx, dz) => (dug.TryGetValue(at.Shifted(dx, dz), out var beside) ? beside.Bed!.Value : bed) + 1);
            var position = new MaskPosition(at, sample, bed, Slope: slope, There: BlockRead.Of(site.World, at.X, bed, at.Z).Block);
            if (rules.FirstOrDefault(rule => Mask.AllHold(rule.Masks, position)) is not { } rule) continue;
            var body = toBody(column.At);
            for (var depth = 0; depth < rule.Depth && bed - depth > 0 && !BlockRead.Of(site.World, at.X, bed - depth, at.Z).IsAir; depth++)
            {
                if (!rule.Replaces(BlockRead.Of(site.World, at.X, bed - depth, at.Z).Block)) break;
                var (id, data) = rule.Material.Resolve(new BucketContext(at.X, bed - depth, at.Z, TerrainBucket.Surface, depth, SlopeDegrees: slope) { Sample = sample });
                yield return new LaidBlock(body.X, bed - depth, body.Z, id, data);
            }
        }
    }

    private IEnumerable<LaidBlock> Bared(IEnumerable<FluidColumn> columns, Func<Column, Column> toMap, Func<Column, Column> toBody) =>
        from column in columns
        where column.Floor <= column.Line
        let at = toMap(column.At)
        where BlockRead.Of(site.World, at.X, column.Floor - 1, at.Z).Is(BlockTag.Surfacing)
        let block = SoilOperations.Covered(site.World, at.X, column.Floor - 1, at.Z, byFluid: true)
        let body = toBody(column.At)
        select block with { X = body.X, Z = body.Z };

    private (IReadOnlyList<FluidColumn> Columns, IReadOnlyList<Column> Dry) Water() =>
        fluid.Shape == FluidShape.Basin ? (Basin(), []) : Dug();

    private IReadOnlyList<FluidColumn> Basin() => fluid.Level is not { } level ? []
        : Flooded(depths.Keys, _ => (int)Math.Floor(level));

    private IReadOnlyList<FluidColumn> Flooded(IEnumerable<Column> cells, Func<Column, int> lineAt) =>
    [
        .. from at in cells
           let top = GroundAt(at, least: 1)
           let line = lineAt(at)
           let map = carry.ToMap(at)
           where top is not null && Pours(map, top.Value, line)
           select new FluidColumn(at, top.Value, line, context.OpenToFluid(map.X, map.Z) && !site.Watered.Contains(map) ? top : null),
    ];

    private IEnumerable<Column> BankOf(IEnumerable<FluidColumn> flooded, Func<int, int, Column> sampleOf) =>
        FluidBed.BasinShoreCells(flooded.Select(column => column.At).ToHashSet(), fluid.Shore, fluid.ShoreWander, fluid.Seed, sampleOf);

    private IReadOnlyList<ColumnCourse> Shore(IEnumerable<Column> cells)
    {
        var claims = site.Dressing.Claims(fluid);
        return
        [
            .. from at in cells
               let map = carry.ToMap(at)
               where context.OpenToFluid(map.X, map.Z) && !claims.Holds(map.X, map.Z) && !site.Watered.Contains(map)
               let top = GroundAt(at, least: 0)
               where top is not null && !WetInAnother(map, top.Value) && Cover.BlockOver(site.World, map.X, top.Value, map.Z).Id != fluid.FluidBlock
               select new ColumnCourse(at, top.Value),
        ];
    }

    private bool WetInAnother(Column map, int top) =>
        (fluid.Shape != FluidShape.Basin || top < fluid.Level) && others.Any(other => depths.ContainsKey(other.ToLocal(map)));

    private IReadOnlyList<BlockPlace> Falls(StackedWater water, IReadOnlyList<FluidBody> bodies)
    {
        var wet = bodies.SelectMany(body => body.Columns).Select(column => column.At).ToHashSet();
        bool Stands(Column at, int lip) => BlockRead.Of(site.World, at.X, lip, at.Z) is var there && (there.Id == fluid.FluidBlock || there.IsAir && wet.Contains(at));
        return
        [
            .. (from column in water.Columns
                let lip = column.Value.Surface - 1
                where Stands(column.Key, lip)
                from beside in column.Key.Beside()
                where !context.SurfaceTop.ContainsKey(beside)
                let free = Cover.FreeUnder(site.World, beside.X, lip + 1, beside.Z).Count
                from down in Enumerable.Range(0, free)
                where lip - down >= water.FallFloor
                select new BlockPlace(beside.X, lip - down, beside.Z)).Distinct(),
        ];
    }

    private int? GroundAt(Column drawn, int least) => carry.ToMap(drawn) is var (x, z) && ground.TryGetValue((x, z), out var top) && top - 1 >= least
        && !DressingPalette.IsStamp(BlockRead.Of(site.World, x, top - 1, z).Id) ? top - 1 : null;

    private bool Pours(Column map, int top, int line) =>
        Enumerable.Range(top + 1, Math.Max(0, line - top)).Any(course => BlockRead.Of(site.World, map.X, course, map.Z).IsAir);
}
