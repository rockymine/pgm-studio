using PgmStudio.Build.Place;
using static PgmStudio.Build.Place.SiteReadings;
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

namespace PgmStudio.Build.Recipes.Fluids;

/// <summary>What the ground decides of one copy of a fluid: which columns it takes and how high it stands.</summary>
public sealed class FluidSite
{
    private static readonly FluidPiece Plain = new();

    private readonly BuildSite site;
    private readonly FluidPiece fluid;
    private readonly Frame carry;
    private readonly IReadOnlyDictionary<Column, int> depths;
    private readonly IReadOnlyDictionary<Column, int> ground;
    private readonly (Func<Column, int?, string?> Bars, Func<Column, int?, IReadOnlyList<string>> Warns) lines;
    private readonly List<(Column Cell, string Line)> warned = [];

    private FluidSite(BuildSite site, Piece piece, FluidPiece fluid)
    {
        (this.site, this.fluid) = (site, fluid);
        carry = fluid.ToFrame().Inverse().Then(piece.Placement.Frame);
        depths = Drawn(fluid);
        ground = site.GroundFor(fluid);
        lines = site.Barred(PieceKinds.Fluid, piece.Id.Unit, ground);
    }

    /// <summary>What a drawn fluid is built from here, or null where it finds no column.</summary>
    public static FluidSettings? Of(BuildSite site, Piece piece, FluidPiece fluid)
    {
        var here = new FluidSite(site, piece, fluid);
        var (columns, dry) = here.Water();
        if (columns.Count == 0 && dry.Count == 0) return null;
        var drawn = fluid.ToFrame();
        return new FluidSettings([.. columns.Select(column => column with { At = drawn.ToLocal(column.At) })], fluid.FluidBlock, [], dry)
        {
            Bared = [.. here.Bared(columns, here.carry.ToMap, drawn.ToLocal)],
            Warned = here.warned,
        };
    }

    /// <summary>What the water of the modifier stack is built from.</summary>
    public static FluidSettings Of(BuildSite site, Piece piece, StackedWater water)
    {
        var here = new FluidSite(site, piece, Plain);
        var columns = here.Flooded(water.Columns.Keys.Order(), at => water.Columns[at].Surface - 1);
        return new FluidSettings(columns, Plain.FluidBlock, here.Falls(water, columns), [])
        {
            Bared = [.. here.Bared(columns, column => column, column => column)],
        };
    }

    private const double PoolShallows = 3;

    private static IReadOnlyDictionary<Column, int> Drawn(FluidPiece fluid) => fluid switch
    {
        { Outline: not { } } => new Dictionary<Column, int>(),
        { Shape: FluidShape.Basin, Outline: { } area } => FluidBed.BasinCells(area).ToDictionary(at => at, _ => 0),
        { Shape: FluidShape.Pool, Outline: { } area } => Depths(FluidBed.PoolCells(area, fluid.Shallows ?? PoolShallows, fluid.Depth)),
        { Outline: { } line } => Depths(FluidBed.Cells(line, fluid.Depth)),
    };

    private static Dictionary<Column, int> Depths(IEnumerable<BedCell> cells) => cells.ToDictionary(cell => new Column(cell.X, cell.Z), cell => cell.Depth);

    private (IReadOnlyList<FluidColumn> Columns, IReadOnlyList<(Column Cell, string Line)> Dry) Dug()
    {
        var bed = depths.Select(cell => (At: cell.Key, Depth: cell.Value, Ground: GroundAt(cell.Key, least: 1))).ToList();
        var line = LineOver([.. bed.Where(cell => cell.Ground is not null).Select(cell => (cell.At, cell.Ground!.Value))]);

        var (columns, dry) = (new List<FluidColumn>(), new List<(Column Cell, string Line)>());
        foreach (var (at, depth, over) in bed)
        {
            if (over is not { } top) continue;
            var (level, map) = (line(at), carry.ToMap(at));
            var barring = lines.Bars(map, null);
            var kept = barring is not null;
            if (kept && !Pours(map, top, level)) dry.Add((map, barring!));
            else
            {
                warned.AddRange(lines.Warns(map, null).Select(line => (map, line)));
                columns.Add(new FluidColumn(at, top, level, kept ? null : Math.Max(0, level - depth)));
            }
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

        var centreline = Centreline.Of(fluid.Line);
        int StationOf(Column at) => (int)Math.Round(Polyline.Nearest(centreline, at.Centre[0], at.Centre[1]).Arc);
        var lows = bed.GroupBy(cell => StationOf(cell.At)).ToDictionary(station => station.Key, station => (double)station.Min(cell => cell.Ground));
        var stations = Enumerable.Range(0, lows.Keys.Max() + 1).Select(station => lows.GetValueOrDefault(station, double.PositiveInfinity)).ToList();
        var lines = Reaches.Floors([.. Reaches.Low(stations, null).Select((low, station) => ((double)station, low))], below: 0, water: 0, site.Map.Fold.RunsBack(fluid.Line));
        return at => (int)lines[StationOf(at)];
    }

    private IEnumerable<LaidBlock> Bared(IEnumerable<FluidColumn> columns, Func<Column, Column> toMap, Func<Column, Column> toBody) =>
        from column in columns
        where column.Floor <= column.Line
        let at = toMap(column.At)
        where BlockRead.Of(site.World, at.X, column.Floor - 1, at.Z).Is(BlockTag.Surfacing)
        let block = SoilOperations.Covered(site.World, at.X, column.Floor - 1, at.Z, byFluid: true)
        let body = toBody(column.At)
        select block with { X = body.X, Z = body.Z };

    private (IReadOnlyList<FluidColumn> Columns, IReadOnlyList<(Column Cell, string Line)> Dry) Water() =>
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
           select new FluidColumn(at, top.Value, line, null),
    ];

    private IReadOnlyList<BlockPlace> Falls(StackedWater water, IReadOnlyList<FluidColumn> columns)
    {
        var wet = columns.Select(column => column.At).ToHashSet();
        bool Stands(Column at, int lip) => BlockRead.Of(site.World, at.X, lip, at.Z) is var there && (there.Id == fluid.FluidBlock || there.IsAir && wet.Contains(at));
        return
        [
            .. (from column in water.Columns
                let lip = column.Value.Surface - 1
                where Stands(column.Key, lip)
                from beside in column.Key.Beside()
                where !site.Terrain.Ground.ContainsKey(beside)
                let free = Cover.Below(site.World, beside.X, lip + 1, beside.Z).Count
                from down in Enumerable.Range(0, free)
                where lip - down >= water.FallFloor
                select new BlockPlace(beside.X, lip - down, beside.Z)).Distinct(),
        ];
    }

    private int? GroundAt(Column drawn, int least) => carry.ToMap(drawn) is var (x, z) && ground.TryGetValue((x, z), out var top) && top - 1 >= least
        && !PlantPalette.IsStamp(BlockRead.Of(site.World, x, top - 1, z).Id) ? top - 1 : null;

    private bool Pours(Column map, int top, int line) =>
        Enumerable.Range(top + 1, Math.Max(0, line - top)).Any(course => BlockRead.Of(site.World, map.X, course, map.Z).IsAir);

    /// <summary>The columns and level of a fluid, or nothing where it finds no ground.</summary>
    public static SiteReading? Read(BuildSite site, Piece piece) =>
        (piece.Settings is StackedWater water ? Of(site, piece, water) : Of(site, piece, (FluidPiece)piece.Settings!)) is { } fluid ? At(piece, 0, fluid) : null;
}
