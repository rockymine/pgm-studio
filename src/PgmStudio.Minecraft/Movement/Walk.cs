using System.Runtime.CompilerServices;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;

namespace PgmStudio.Minecraft.Movement;

/// <summary>The ground one walk runs over, at whichever fidelity the caller has.
///
/// <para>A plan states a piece's surface and a build zone's extent; a built world holds columns and a
/// buildability verdict. Those are different inputs and neither can pretend to be the other, so what is
/// shared is not a reader but the <b>answer</b> each one produces per cell: can it be stood on, can it be
/// bridged, how high is it, and is it water. A caller fills this in from what it has.</para>
///
/// <para><see cref="BlocksPerCell"/> is what makes both fidelities answer in the same unit. A plan is drawn
/// in cells of several blocks each and a world in blocks, and every number this walk returns is in
/// <b>blocks</b>.</para></summary>
/// <param name="Ground">Places a player stands on for nothing.</param>
/// <param name="Bridgeable">Places a player crosses by placing one block — a build zone, or buildable void.
/// A place in both sets is ground; the block is only charged where there is nothing to stand on.</param>
/// <param name="Bounds">The extent every place falls inside, which the clearance read needs to know where
/// the outside is.</param>
/// <param name="BlocksPerCell">How many blocks one cell is across.</param>
/// <param name="Water">Cells a player swims. Swimming crosses freely and costs no block; it is slower, so
/// it multiplies the distance of the cells it covers. A plan has no water and leaves this null.</param>
/// <param name="Clear">How many blocks are open above each place before the next solid one. It is what says
/// a storey is enclosed: a player builds up through open air and falls down through it, so a step between two
/// places is only a step where the span between them fits under the lower one's clearance. A place absent
/// from it has open sky, which is every place on a board with nothing stacked over it.</param>
/// <param name="Lifts">The ladders, vines and water columns of each cell (<see cref="WalkLift"/>): a step may
/// leave a place from anywhere on the lift it stands on and arrive anywhere on the lift of the place it
/// reaches, for the blocks climbed. A plan has none and leaves this null.</param>
public sealed record WalkGround(
    IReadOnlySet<WalkPlace> Ground,
    IReadOnlySet<WalkPlace> Bridgeable,
    ColumnRect Bounds,
    int BlocksPerCell = 1,
    IReadOnlySet<Column>? Water = null,
    IReadOnlyDictionary<WalkPlace, int>? Clear = null,
    IReadOnlyDictionary<Column, WalkLift[]>? Lifts = null)
{
    /// <summary>Every place a route may enter — ground plus what can be bridged onto. Computed once at
    /// construction, because the solve asks it per neighbour and a union rebuilt per call would dominate the
    /// walk. It is therefore <b>copied verbatim by <c>with</c></b>: narrowing the ground for a team means
    /// constructing a new <see cref="WalkGround"/>, never copying one and replacing its sets.</summary>
    public IReadOnlySet<WalkPlace> Passable { get; } = Union(Ground, Bridgeable);

    /// <summary>The places of each cell, lowest first.</summary>
    public IReadOnlyDictionary<Column, WalkPlace[]> Stacks => _stacks ??= Stack(Passable);

    private Dictionary<Column, WalkPlace[]>? _stacks;

    private Dictionary<Column, WalkPlace[]>? KnownStacks { init => _stacks = value; }

    /// <summary>Every cell holding at least one place.</summary>
    public IReadOnlySet<Column> Footprint => _footprint ??= [.. Passable.Select(place => place.Cell)];

    private HashSet<Column>? _footprint;

    /// <summary>Whether this walk takes running jumps (<see cref="Jump"/>): true on ground read from a world's
    /// own blocks, where a cell with no place is a gap; false on a plan's cells, where it may be a wall.</summary>
    public bool Jumps { get; init; }

    /// <summary>The ground each cell of the world has before a walk narrowed it.</summary>
    public IReadOnlyDictionary<Column, WalkPlace[]> Floors
    {
        get => _floors ??= Stack(Ground);
        init => _floors = value;
    }

    private IReadOnlyDictionary<Column, WalkPlace[]>? _floors;

    /// <summary>Every solid span of each cell, or null on ground stated without its blocks.</summary>
    public IReadOnlyDictionary<Column, (int Floor, int TopCourse)[]>? Solid { get; init; }

    /// <summary>The course at and over which nobody places a block, or null without a build ceiling.</summary>
    public int? Ceiling { get; init; }

    /// <summary>Whether a player may break the block at a place, or null where every block may be broken.</summary>
    public Func<int, int, int, bool>? Breakable { get; init; }

    /// <summary>Whether a player gets from height <paramref name="leave"/> up to <paramref name="arrive"/> in a cell:
    /// on blocks placed under the ceiling, else on stairs broken into what stands there.</summary>
    public bool Climbs(int leave, int arrive, Column cell) =>
        Ceiling is not { } ceiling || arrive - leave <= Step.MaxWalk || arrive <= ceiling + Step.MaxWalk
        || Enumerable.Range(leave, arrive - leave).All(course => Stands(cell, course) && Breakable?.Invoke(cell.X, course, cell.Z) != false);

    private bool Stands(Column cell, int course) =>
        Solid?.GetValueOrDefault(cell)?.Any(span => span.Floor <= course && course <= span.TopCourse) == true;

    private HashSet<WalkPlace>? _rims;

    /// <summary>The places a jump is taken from: those beside a cell with nowhere to stand at their own height
    /// or one under it, so a jump is only ever tried over a gap. Worked out on first ask, and carried by
    /// <c>with</c> like the sets above.</summary>
    public IReadOnlySet<WalkPlace> Rims => _rims ??= [.. Passable.Where(place =>
        Around.Any(side => !HasFloorFrom(place.Cell.Shifted(side.Dx, side.Dz), place.Y - 1)))];

    private static readonly IReadOnlyList<(int Dx, int Dz)> Around = Column.Steps(Neighbours.Eight);

    /// <summary>Whether a cell holds ground at <paramref name="y"/> or above (<see cref="Floors"/>).</summary>
    public bool HasFloorFrom(Column cell, int y)
        => Floors.TryGetValue(cell, out var places) && places.Any(place => place.Y >= y);

    /// <summary>The lowest place of a cell, or null where it holds none.</summary>
    public WalkPlace? Stand(Column cell) =>
        Stacks.TryGetValue(cell, out var places) && places.Length > 0 ? places[0] : null;

    /// <summary>The place in a cell nearest the height <paramref name="y"/>.</summary>
    public WalkPlace? Nearest(Column cell, int y) =>
        Stacks.TryGetValue(cell, out var places) && places.Length > 0
            ? places.MinBy(place => Math.Abs(place.Y - y))
            : null;

    /// <summary>How many blocks are open over a place before the next solid one, unbounded where nothing is
    /// stacked over it.</summary>
    public int ClearAbove(WalkPlace place) => Clear?.GetValueOrDefault(place, int.MaxValue) ?? int.MaxValue;

    /// <summary>The height of the first solid block over a place, or null where the place is under open sky.</summary>
    public int? RoofOver(WalkPlace place) => ClearAbove(place) is var clear and not int.MaxValue ? place.Y + clear : null;

    /// <summary>The same ground where the blocks in <paramref name="floating"/> roof no place, and the solid block over them does.</summary>
    public WalkGround Uncovered(IReadOnlyDictionary<Column, CourseSet> floating)
    {
        if (Clear is null || floating.Count == 0) return this;
        var clear = new Dictionary<WalkPlace, int>(Clear.Count);
        foreach (var (place, room) in Clear)
        {
            if (!floating.TryGetValue(place.Cell, out var passed) || !passed.Contains(place.Y + room)) clear[place] = room;
            else if (Roof(place, passed) is { } roof) clear[place] = roof - place.Y;
        }
        return this with { Clear = clear };
    }

    private int? Roof(WalkPlace place, CourseSet passed) =>
        (Solid?.GetValueOrDefault(place.Cell) ?? [])
            .Select(span => CourseSet.Span(Math.Max(span.Floor, place.Y), span.TopCourse).Except(passed))
            .Where(left => !left.IsEmpty).Select(left => (int?)left.Lowest).Min();

    /// <summary>Whether nothing solid stands over a place.</summary>
    public bool UnderSky(WalkPlace place) => RoofOver(place) is null;

    /// <summary>Whether one place is a step from another. A player builds up through open air and falls down
    /// through it, so the span between two places has to fit under the clearance of the lower one: a gallery
    /// roofed sixteen blocks up is not a step from a deck twenty-six blocks over it, and the same gallery
    /// where the roof is cut away is. On a board with nothing stacked over it every place has open sky, so
    /// this never refuses a step.</summary>
    public bool Steps(WalkPlace from, WalkPlace to) => Fits(from.Y, to.Y, from, to);

    /// <summary>Whether a move between heights <paramref name="leave"/> and <paramref name="arrive"/> fits
    /// under the clearance of the lower of the two places it joins — <see cref="Steps"/> for a step taken off
    /// or onto a lift, where the heights moved between are not the places' own.</summary>
    public bool Fits(int leave, int arrive, WalkPlace from, WalkPlace to)
        => (long)Math.Abs(leave - arrive) + Walk.Headroom <= ClearAbove(from.Y <= to.Y ? from : to);

    /// <summary>The lift a place stands on, or null where its cell has none that holds it.</summary>
    public WalkLift? LiftAt(WalkPlace place)
    {
        if (Lifts is null || !Lifts.TryGetValue(place.Cell, out var lifts)) return null;
        foreach (var lift in lifts)
            if (lift.Holds(place.Y)) return lift;
        return null;
    }

    private static HashSet<WalkPlace> Union(IReadOnlySet<WalkPlace> ground, IReadOnlySet<WalkPlace> bridgeable)
    {
        var all = new HashSet<WalkPlace>(ground);
        all.UnionWith(bridgeable);
        return all;
    }

    private static Dictionary<Column, WalkPlace[]> Stack(IEnumerable<WalkPlace> places)
    {
        var cells = new Dictionary<Column, List<WalkPlace>>();
        foreach (var place in places)
        {
            if (!cells.TryGetValue(place.Cell, out var stack)) cells[place.Cell] = stack = [];
            stack.Add(place);
        }
        var stacks = new Dictionary<Column, WalkPlace[]>(cells.Count);
        foreach (var (cell, stack) in cells)
        {
            var sorted = stack.ToArray();
            if (sorted.Length > 1) Array.Sort(sorted, (one, other) => one.Y.CompareTo(other.Y));
            stacks[cell] = sorted;
        }
        return stacks;
    }

    /// <summary>The same ground restricted to the cells in <paramref name="keep"/>, every storey of each.</summary>
    public WalkGround Narrowed(IReadOnlySet<Column> keep) => Narrowed(place => keep.Contains(place.Cell));

    /// <summary>The same ground restricted to the places <paramref name="keep"/> admits — what a caller wants
    /// when some are out of bounds for this walk in particular, such as the storeys an <c>enter</c> rule bars
    /// a team from. Constructed rather than copied, because <see cref="Passable"/> is captured once and
    /// <c>with</c> would carry the wider set through.</summary>
    public WalkGround Narrowed(Func<WalkPlace, bool> keep)
    {
        var stacks = new Dictionary<Column, WalkPlace[]>(Stacks.Count);
        foreach (var (cell, stack) in Stacks)
            if (Array.FindAll(stack, place => keep(place)) is { Length: > 0 } kept) stacks[cell] = kept;
        return new(
            new HashSet<WalkPlace>(Ground.Where(keep)),
            new HashSet<WalkPlace>(Bridgeable.Where(keep)),
            Bounds, BlocksPerCell, Water, Clear, Lifts)
        { Jumps = Jumps, Floors = Floors, Solid = Solid, Ceiling = Ceiling, Breakable = Breakable, KnownStacks = stacks };
    }

    /// <summary>The board a set of solid spans makes: every place a player can stand in them, with the room
    /// over each. Nothing is bridgeable — a caller that knows where a block may be placed adds that itself —
    /// so this is the ground as the world's own geometry states it.</summary>
    /// <param name="columns">Every solid span, as <c>(x, z, floor, top)</c>. A cell may appear more than
    /// once, and a cell whose spans offer nowhere to stand contributes no place.</param>
    /// <param name="props">Every span a prop stamped, in the same shape: solid over the ground it stands in,
    /// and never a place of its own (<see cref="Walk.Standing"/>).</param>
    /// <param name="lifts">Every ladder, vine and water column, by cell.</param>
    public static WalkGround OfSpans(
        IEnumerable<(int X, int Z, int YFloor, int YTopCourse)> columns,
        IEnumerable<(int X, int Z, int YFloor, int YTopCourse)> props,
        IEnumerable<(int X, int Z, WalkLift Lift)>? lifts = null)
    {
        var stacks = new Dictionary<Column, List<(int Floor, int TopCourse)>>();
        foreach (var (x, z, floor, top) in columns)
        {
            if (!stacks.TryGetValue((x, z), out var spans)) stacks[(x, z)] = spans = [];
            spans.Add((floor, top));
        }
        var propStacks = new Dictionary<Column, List<(int Floor, int TopCourse)>>();
        foreach (var (x, z, floor, top) in props)
        {
            if (!propStacks.TryGetValue((x, z), out var spans)) propStacks[(x, z)] = spans = [];
            spans.Add((floor, top));
        }

        var ground = new HashSet<WalkPlace>();
        var clear = new Dictionary<WalkPlace, int>();
        foreach (var (cell, spans) in stacks)
            foreach (var (top, room) in Walk.Standing(spans, propStacks.GetValueOrDefault(cell) ?? []))
            {
                var place = new WalkPlace(cell.X, cell.Z, top);
                ground.Add(place);
                if (room != int.MaxValue) clear[place] = room;
            }

        var footprint = ground.Select(place => place.Cell).ToHashSet();
        return new WalkGround(ground, new HashSet<WalkPlace>(),
            footprint.Count == 0 ? ColumnRect.FromSize(0, 0, 0, 0) : ColumnRect.Around(footprint), 1, null, clear,
            ByCell(lifts))
        {
            Jumps = true,
            Solid = stacks.Keys.Union(propStacks.Keys).ToDictionary(cell => cell, cell =>
                (stacks.GetValueOrDefault(cell) ?? []).Concat(propStacks.GetValueOrDefault(cell) ?? []).ToArray()),
        };
    }

    /// <summary>The ground of a board the studio built, with the void a player may build across.</summary>
    /// <param name="columns">Every solid span a player may stand on.</param>
    /// <param name="props">Every span a prop stamped, solid and never a place to stand.</param>
    /// <param name="granted">Every column a player may build across.</param>
    /// <param name="water">Cells a player swims, or null on a board with none.</param>
    /// <param name="lifts">Every ladder, vine and water column, by cell.</param>
    /// <param name="ceiling">The course at and over which nobody places a block, or null without a build ceiling; a
    /// bridge is laid no higher.</param>
    public static WalkGround OfBuilt(
        IEnumerable<(int X, int Z, int YFloor, int YTopCourse)> columns,
        IEnumerable<(int X, int Z, int YFloor, int YTopCourse)> props,
        IEnumerable<Column> granted,
        IReadOnlySet<Column>? water = null,
        IEnumerable<(int X, int Z, WalkLift Lift)>? lifts = null,
        int? ceiling = null)
    {
        var solid = OfSpans(columns, props, lifts);
        var floor = new Dictionary<Column, int>();
        foreach (var place in solid.Ground)
            if (!floor.TryGetValue(place.Cell, out var lowest) || place.Y < lowest) floor[place.Cell] = place.Y;

        var open = granted.Where(cell => !floor.ContainsKey(cell)).ToHashSet();
        var bridgeable = Levelled(open, floor);
        if (ceiling is { } top) bridgeable = [.. bridgeable.Select(place => place.Y > top ? place with { Y = top } : place)];
        var all = floor.Keys.Concat(open).ToHashSet();
        return new WalkGround(solid.Ground, bridgeable,
            all.Count == 0 ? ColumnRect.FromSize(0, 0, 0, 0) : ColumnRect.Around(all), 1, water, solid.Clear, solid.Lifts)
        { Jumps = true, Solid = solid.Solid, Ceiling = ceiling };
    }

    /// <summary>Every open cell a bridge can reach, at the height of the ground nearest it.</summary>
    /// <param name="open">The cells a player may build across.</param>
    /// <param name="floor">Each cell's lowest standing height; gains every cell reached.</param>
    public static HashSet<WalkPlace> Levelled(IReadOnlySet<Column> open, Dictionary<Column, int> floor)
    {
        var queue = new Queue<Column>();
        foreach (var cell in open)
            foreach (var side in cell.Beside())
                if (floor.ContainsKey(side)) { queue.Enqueue(side); break; }

        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            foreach (var side in cell.Beside())
                if (open.Contains(side) && floor.TryAdd(side, floor[cell])) queue.Enqueue(side);
        }
        return [.. open.Where(floor.ContainsKey).Select(cell => new WalkPlace(cell.X, cell.Z, floor[cell]))];
    }

    /// <summary>Lifts gathered by cell, or null where there are none.</summary>
    public static IReadOnlyDictionary<Column, WalkLift[]>? ByCell(IEnumerable<(int X, int Z, WalkLift Lift)>? lifts)
    {
        var byCell = (lifts ?? []).GroupBy(entry => new Column(entry.X, entry.Z))
            .ToDictionary(group => group.Key, group => group.Select(entry => entry.Lift).ToArray());
        return byCell.Count == 0 ? null : byCell;
    }

    /// <summary>Level ground made of a set of cells, one place in each and nothing bridged.</summary>
    /// <param name="cells">Every cell a player may stand on.</param>
    /// <param name="blocksPerCell">How many blocks one cell is across.</param>
    public static WalkGround Over(IReadOnlySet<Column> cells, int blocksPerCell = 1)
        => new(cells.Select(cell => new WalkPlace(cell.X, cell.Z, 0)).ToHashSet(), new HashSet<WalkPlace>(),
               cells.Count == 0 ? ColumnRect.FromSize(0, 0, 0, 0) : ColumnRect.Around(cells), blocksPerCell);
}


/// <summary>What one journey costs. Four answers, each in its own unit, and none of them a score:
/// routes are not weighed against each other, so a consumer reads the field its rule is stated in.</summary>
/// <param name="Distance">How far it is, in <b>blocks</b> — the octile measure rounded, so a diagonal run
/// costs the 1.41 a player actually walks rather than the 2 an axis-aligned staircase reports.</param>
/// <param name="Blocks">How many blocks the player must <b>place</b> to make the journey: one per block of
/// climb over the free rise, and one per cell of void bridged. A climb over the build ceiling counts the same
/// though its blocks are broken out instead. This is the number a kit budget is compared
/// against.</param>
/// <param name="Drops">How many times the route falls further than <see cref="Step.MaxSafeFall"/>. A fall is
/// not a wall — every kit carries a water bucket — so it costs no block and refuses no route; it is counted
/// because stopping to place and drink one is a delay the distance does not show.</param>
/// <param name="WorstDrop">The deepest of those falls, in blocks. Zero when there are none.</param>
public readonly record struct WalkCost(int Distance, int Blocks, int Drops, int WorstDrop);

/// <summary>One journey: the cells it passes through, and what it cost.</summary>
public sealed record WalkPath(IReadOnlyList<WalkPlace> Places, WalkCost Cost)
{
    /// <summary>The columns of the route, in order.</summary>
    public IReadOnlyList<Column> Cells => [.. Places.Select(place => place.Cell)];
}

/// <summary>Which question a walk is answering, since a board can offer two different best routes and the
/// difference between them is worth reading.</summary>
public enum WalkAim
{
    /// <summary>The shortest way there, reporting what it costs to build. What a distance rule means.</summary>
    Travel,

    /// <summary>The way there that asks for the fewest placed blocks, reporting how far round it goes. What
    /// a kit budget is answered against.</summary>
    Reach,

    /// <summary>The way a player would actually take: among the routes no more than <see cref="Walk.Detour"/>
    /// blocks longer than the shortest, the one keeping furthest off an edge. What a traffic or a coverage
    /// read wants, and what a picture of a journey should draw.
    ///
    /// <para>It is a separate question rather than a stronger tie-break because standoff costs distance. A
    /// neck ten cells across is crossed at a clearance of 1 or, for 2.36 blocks more on a 120-block walk, at
    /// its widest 5; ordered strictly after distance, no tie-break can ever pay that. Ordered before it,
    /// nothing would stop a route wandering. The allowance is the bound, and it is the same number a corridor
    /// is claimed with — one quantity, three consumers.</para></summary>
    Comfort,

    /// <summary>The shortest way there once placed blocks, drops past a block and sprint jumps count as walking.</summary>
    Careful,
}

/// <summary>
/// The one traversal every distance in the studio is measured with.
///
/// <para>It is eight-connected because a player walks diagonally, and it counts a diagonal as the
/// <see cref="Diagonal"/> hundredths of a block it is rather than as one step. It charges a climb in the
/// blocks a player places to get up it, bridges void at one block a cell, counts a fall without pricing it,
/// slows through water, climbs a ladder, a vine or a water column (<see cref="WalkLift"/>) for the blocks
/// climbed, and takes a running jump across a gap the sprint jump clears (<see cref="Jump"/>). Nothing in it is weighted: there are no preference coefficients to calibrate,
/// only quantities, each in the unit its own rule is stated in.</para>
///
/// <para>Where two routes tie on the answers above, the one whose worst moment is furthest from the void
/// wins. That is not a fifth cost — it decides nothing a rule reads — it is what stops a route hugging a
/// border because the border is the short way round a bend. A tie-break can only buy standoff that is free,
/// though, and standoff usually costs a little distance: <see cref="WalkAim.Comfort"/> is the aim that pays
/// for it.</para>
/// </summary>
public static class Walk
{
    private const int SeatSearch = 4;

    /// <summary>The place nearest a box's middle where a player stands to reach it, beside the box first, or null.</summary>
    public static WalkPlace? SeatBy(BlockCuboid box, WalkGround ground) =>
        SeatBy(box, ground, beside: true) ?? SeatBy(box, ground, beside: false);

    private static WalkPlace? SeatBy(BlockCuboid box, WalkGround ground, bool beside)
    {
        var middle = box.Middle();
        WalkPlace? best = null;
        var bestDistance = double.MaxValue;
        foreach (var cell in box.Footprint.Grown(SeatSearch).CellsAlongZ())
        {
            if (beside && box.Footprint.Contains(cell)) continue;
            if (!ground.Stacks.TryGetValue(cell, out var places)) continue;
            foreach (var place in places)
            {
                if (place.Y > box.MinY + 1) continue;
                var distance = (cell.At(place.Y) - middle).Length;
                if (distance < bestDistance) (best, bestDistance) = (place, distance);
            }
        }
        return best;
    }

    /// <summary>An orthogonal step, in hundredths of a block.</summary>
    public const int Straight = 100;

    /// <summary>A diagonal step, in hundredths of a block — √2 to two places.</summary>
    public const int Diagonal = 141;

    /// <summary>How many blocks of walking a block fallen past <see cref="Step.MaxSafeFall"/> is worth when a route is
    /// chosen, whatever the aim: a fall that hurts is taken only where it saves that much walking. It moves the
    /// choice and never the answer, which reports the route's own distance and its drops.</summary>
    public const int FallWeight = 2;

    /// <summary>How many blocks of walking a careful walk charges each block dropped past the first.</summary>
    public const int CarefulDrop = 30;

    /// <summary>How many blocks of walking a careful walk charges each sprint jump across a gap.</summary>
    public const int CarefulJump = 30;

    /// <summary>How many blocks of walking a careful walk charges each block a player places.</summary>
    public const int CarefulBlock = 30;

    /// <summary>How many clear blocks a surface needs over it before a player can stand there. A surface
    /// without them is a floor under something — a house's ground course, a ledge under an overhang — and a
    /// column offers one <see cref="WalkPlace"/> for each surface that has them. A walled cell without this
    /// test reads at the floor inside the wall, and a route walks through the house for nothing.</summary>
    public const int Headroom = 2;

    /// <summary>What swimming multiplies a distance by. You cross water freely and slowly.</summary>
    public const int WaterSlowdown = 2;

    /// <summary>How much room either side a route wants, in blocks, before it is treated as hugging an edge.
    /// A lateral standoff, which is a different quantity from <see cref="Detour"/>'s length budget however
    /// alike the two numbers look.</summary>
    public const int ClearanceWanted = 10;

    /// <summary>How far out of their way a player will go, in blocks: a journey may claim any cell on a walk
    /// no more than this much longer than the shortest. Since visiting a cell <c>m</c> blocks off the direct
    /// line and coming back costs about <c>2m</c>, ten blocks of allowance is a lane about ten blocks wide —
    /// and a there-and-back down some spur is charged the same way, which is what keeps a corridor off ground
    /// that leads nowhere.
    ///
    /// <para>An <b>allowance</b>, not a fraction of the distance. A 30% budget on a long walk is a hundred
    /// blocks of slack and admits nearly everything: on the traced maps the share of ground no journey covers
    /// runs 26.1% under the geodesics and <b>0% at both 15% and 30%</b>. A ratio that erases the measure is
    /// not a wider reading of it.</para>
    ///
    /// <para><b>Ten is calibrated, not assumed.</b> It is the value that reproduces the author's own reading
    /// of the one board known to carry dead ground — run 4's `wheal-hazel`, whose eighty-block neutral bar
    /// crosses a twenty-block build zone. Against the author's marks: `works-lo-w` and `west-spur` dead
    /// (100%, 100%), `works-yard` and `moor` about half (50%, 50%), the bar about two thirds (62%, and the
    /// original review measured 60.2% at block resolution). Its rebuild `wheal-hazel-v2` reads <b>0%</b>. A
    /// tolerance for going out of one's way is not the same quantity as the width of a lane a player spreads
    /// across, and it is the smaller of the two.</para></summary>
    public const int Detour = 10;

    /// <summary>Every place a player can stand over one column's solid spans, with how many blocks are open
    /// over each before the next solid one. A surface qualifies when <see cref="Headroom"/> blocks above it
    /// are clear and the world has room for a head there; a column offering none answers empty, and a column
    /// with two answers twice.
    ///
    /// <para>The one definition of where a player stands, so a world the studio built and the same world
    /// scanned back cannot disagree about it. Answers lowest first.</para>
    ///
    /// <para><b>A prop's volume is out of the walk.</b> A tree's trunk and crown and a boulder are solid —
    /// they take a place's headroom and roof it like any block — but their tops are never a place to stand, so
    /// a crown hanging over the void leaves the column void and a crown over a field leaves the field.</para>
    /// </summary>
    /// <param name="spans">The column's solid runs, as <c>(floor, top course)</c>, in any order.</param>
    /// <param name="props">The column's runs a prop stamped, as <c>(floor, top course)</c>: solid, and never
    /// stood on.</param>
    public static IEnumerable<(int Top, int Clear)> Standing(
        IReadOnlyCollection<(int Floor, int TopCourse)> spans, IReadOnlyCollection<(int Floor, int TopCourse)> props)
    {
        var solid = spans.Concat(props).ToList();
        foreach (var (_, top) in spans.OrderBy(span => span.TopCourse))
        {
            var stand = top + 1;
            if (stand + Headroom > VoxelWorld.MaxHeight) continue;
            if (solid.Any(span => span.Floor <= stand + Headroom - 1 && stand <= span.TopCourse)) continue;

            // The lowest solid floor at or above this surface is its ceiling; nothing above it is sky.
            var ceiling = solid.Select(span => span.Floor)
                               .Where(floor => floor >= stand).DefaultIfEmpty(int.MaxValue).Min();
            yield return (stand, ceiling == int.MaxValue ? int.MaxValue : Math.Max(0, ceiling - stand));
        }
    }

    private static readonly (int Dx, int Dz)[] Sides = [.. Column.Steps(Neighbours.Eight)];

    /// <summary>One step, its length in hundredths of a cell, and the blocks climbed and fallen between the heights crossed at.</summary>
    internal readonly record struct WalkStep(WalkPlace Next, bool Diagonal, int Hundredths, int Rise, int Fall)
    {
        /// <summary>The blocks a player places to make the step: every block of rise over the free one.</summary>
        public int Blocks => Math.Max(0, Rise - Step.MaxWalk);
    }

    /// <summary>Adds every place one step from <paramref name="place"/> to a list the caller holds.</summary>
    internal static void AddSteps(WalkPlace place, WalkGround ground, List<WalkStep> steps)
    {
        var here = place.Cell;
        foreach (var (dx, dz) in Sides)
        {
            var side = here.Shifted(dx, dz);
            if (!ground.Stacks.TryGetValue(side, out var stack)) continue;
            // A diagonal squeezes between two cells, and a player walks it only where there is ground on
            // both. One void side is a corner cut over a drop: the two ends are joined by the L through the
            // solid side, which is the route and costs what it costs.
            if (dx != 0 && dz != 0
                && (!ground.Footprint.Contains(here.Shifted(dx, 0))
                    || !ground.Footprint.Contains(here.Shifted(0, dz)))) continue;

            foreach (var next in stack)
                if (Priced(place, next, dx != 0 && dz != 0, ground) is { } step) steps.Add(step);
        }

        if (!Leaps(place, ground)) return;
        foreach (var offset in Jumps)
        {
            if (!ground.Stacks.TryGetValue(here.Shifted(offset.X, offset.Z), out var landing)) continue;
            foreach (var next in landing)
                if (Leap(place, next, offset, ground) is { } step) steps.Add(step);
        }
    }

    private sealed record JumpOffset(int X, int Z, int Distance, double Gap, Column[] Over);

    /// <summary>Every offset a jump of up to <see cref="Jump.MaxGap"/> blocks lands at, by offset.</summary>
    private static readonly Dictionary<(int X, int Z), JumpOffset> JumpOffsets = Offsets();

    private static readonly JumpOffset[] Jumps = [.. JumpOffsets.Values];

    private static Dictionary<(int X, int Z), JumpOffset> Offsets()
    {
        var offsets = new Dictionary<(int X, int Z), JumpOffset>();
        var start = new Column(0, 0);
        foreach (var landing in start.Within(Jump.MaxGap + 1).CellsAlongZ())
        {
            var gap = ShapeRelation.Of(start.Within(0), landing.Within(0)).Distance;
            if (gap is < 1 or > Jump.MaxGap) continue;
            offsets[landing] = new JumpOffset(landing.X, landing.Z, (int)Math.Round(start.DistanceTo(landing) * Straight), gap, [.. start.PassedTo(landing)]);
        }
        return offsets;
    }

    /// <summary>Whether a jump is tried from a place at all: on ground that takes them, from the rim of a gap,
    /// with room over it to leave the ground.</summary>
    private static bool Leaps(WalkPlace place, WalkGround ground)
        => ground.Jumps && ground.Rims.Contains(place) && ground.ClearAbove(place) >= Jump.Headroom;

    /// <summary>A running jump from ground to ground across a gap, or null where it is not one: landing at most
    /// a block higher and inside the sprint jump's reach for that rise (<see cref="Jump.Clears"/>), over
    /// cells with nowhere to stand at or a block under the lower end, and with nothing solid along the line
    /// from there up to the player's body over the higher end. It places no block and costs the straight-line
    /// distance across.</summary>
    private static WalkStep? Leap(WalkPlace from, WalkPlace to, JumpOffset offset, WalkGround ground)
    {
        var rise = to.Y - from.Y;
        // A jump is from ground to ground. A cell a player would bridge is air until the block is there, and a
        // crossing bridged part way and jumped the rest is priced as the bridge.
        if (rise > 1 || !ground.Ground.Contains(from) || !ground.Ground.Contains(to) || !Jump.Clears(offset.Gap, rise))
            return null;
        var low = Math.Min(from.Y, to.Y) - 1;
        var body = Math.Max(from.Y, to.Y) + Jump.Headroom;
        foreach (var (dx, dz) in offset.Over)
        {
            var cell = from.Cell.Shifted(dx, dz);
            if (ground.HasFloorFrom(cell, low)) return null;
            if (ground.Solid is { } solid)
            {
                // A block one under the lower end is ground a place at that end's own height would stand on.
                if (solid.TryGetValue(cell, out var spans) && spans.Any(span => span.Floor < body && span.TopCourse >= low - 1))
                    return null;
            }
            else if (ground.Floors.TryGetValue(cell, out var under)
                && under.Any(place => ground.RoofOver(place) is { } roof && roof < body))
                return null;
        }
        return new WalkStep(to, offset.X != 0 && offset.Z != 0, offset.Distance, Math.Max(0, rise), Math.Max(0, -rise));
    }

    /// <summary>The step a route takes between two of its places, priced as the walk prices it: a step to a
    /// neighbouring cell, or a jump to one further off.</summary>
    private static WalkStep? StepOf(WalkPlace from, WalkPlace to, WalkGround ground)
    {
        var (dx, dz) = from.Cell.OffsetTo(to.Cell);
        if (from.Cell.StepsTo(to.Cell) <= 1) return Priced(from, to, dx != 0 && dz != 0, ground);
        return Leaps(from, ground) && JumpOffsets.TryGetValue((dx, dz), out var offset) ? Leap(from, to, offset, ground) : null;
    }

    /// <summary>The step from one place to a neighbouring one, or null where it does not fit under the
    /// clearance. Off a lift a player leaves from any height on it, and onto one arrives at any height on it
    /// and climbs to the place: of those, the step taken is the one placing fewest blocks, then falling least
    /// past <see cref="Step.MaxSafeFall"/>, then climbing least. Where neither place is on a lift it is the plain
    /// step between their own heights.</summary>
    private static WalkStep? Priced(WalkPlace from, WalkPlace to, bool diagonal, WalkGround ground)
    {
        var flat = (diagonal ? Diagonal : Straight) * (ground.Water?.Contains(to.Cell) == true ? WaterSlowdown : 1);
        var leave = ground.LiftAt(from);
        var enter = ground.LiftAt(to);
        if (leave is null && enter is null)
            return ground.Steps(from, to) && ground.Climbs(from.Y, to.Y, to.Cell)
                ? new WalkStep(to, diagonal, flat, Math.Max(0, to.Y - from.Y), Math.Max(0, from.Y - to.Y))
                : null;

        var (leaveLow, leaveHigh) = leave is { } off ? (Math.Min(off.Low, from.Y), off.High) : (from.Y, from.Y);
        var (enterLow, enterHigh) = enter is { } on ? (Math.Min(on.Low, to.Y), on.High) : (to.Y, to.Y);
        WalkStep? best = null;
        (int Blocks, int Drop, int Climbed) bestKey = default;
        for (var height = leaveLow; height <= leaveHigh; height++)
        {
            // Arrive inside the free band where the lift allows it, nearest the place; else at its nearer end.
            var arrive = enterHigh < height - Step.MaxSafeFall ? enterHigh
                : enterLow > height + Step.MaxWalk ? enterLow
                : Math.Clamp(to.Y, Math.Max(enterLow, height - Step.MaxSafeFall), Math.Min(enterHigh, height + Step.MaxWalk));
            if (!ground.Fits(height, arrive, from, to) || !ground.Climbs(height, arrive, to.Cell)) continue;

            var climbed = Math.Abs(height - from.Y) + Math.Abs(arrive - to.Y);
            var step = new WalkStep(to, diagonal, flat + climbed * Straight,
                Math.Max(0, arrive - height), Math.Max(0, height - arrive));
            var key = (step.Blocks, step.Fall > Step.MaxSafeFall ? step.Fall : 0, climbed);
            if (best is null || key.CompareTo(bestKey) < 0) (best, bestKey) = (step, key);
        }
        return best;
    }

    /// <summary>Which places can reach each other, as a place → component id map with ids from 1. Two places
    /// share an id exactly when a route runs between them, so a deck and the gallery under it are one component
    /// only where something joins them. <para>The flood is over the same edges <see cref="Between"/> solves
    /// across, which is what stops a connectivity verdict and a distance disagreeing about whether there is a
    /// way.</para>
    /// <para><paramref name="rise"/> is what separates two questions a board is asked. Unbounded — the default —
    /// a step is any the clearance admits, however high, because a player carries blocks and pays for the climb:
    /// that is whether anyone <b>can</b> get there, which is what a gate refusing an unreachable objective means.
    /// Bounded to <see cref="Step.MaxWalk"/> it is whether the ground itself <b>joins</b>, since a rise the player
    /// has to build is a way nobody drew. The bound applies to a fall too: a cliff a player can only drop off is
    /// not a connection between the two sides of it.</para>
    /// <para><b>rise</b> — The tallest step between two places, up or down, that counts as joining
    /// them.</para></summary>
    public static Dictionary<WalkPlace, int> Components(WalkGround ground, int rise = int.MaxValue)
    {
        var labels = new Dictionary<WalkPlace, int>();
        var id = 0;
        foreach (var start in ground.Passable)
        {
            if (labels.ContainsKey(start)) continue;
            id++;
            foreach (var place in Reached(start, ground, rise, rise, next => !labels.ContainsKey(next))) labels[place] = id;
        }
        return labels;
    }

    /// <summary>Every place walked to from <paramref name="from"/> through places <paramref name="within"/> takes, no step past the bounds.</summary>
    public static IReadOnlySet<WalkPlace> Reached(WalkPlace from, WalkGround ground, int rise, int fall, Func<WalkPlace, bool> within) =>
        WalkSearches.Of(ground).Reached(from, rise, fall, within);

    private static Dictionary<Column, int> Clearance(WalkGround ground) =>
        Clearances.GetValue(ground, board =>
        {
            var bounds = board.Bounds;
            return Columns.Of(board.Footprint)
                .StepsIn(within: new ColumnRect(bounds.MinX, bounds.MinZ, bounds.MaxX, bounds.MaxZ))
                .ToDictionary(entry => entry.Key, entry => entry.Value + 1);
        });

    private static readonly ConditionalWeakTable<WalkGround, Dictionary<Column, int>> Clearances = new();

    internal static Dictionary<Column, int> ClearanceUpTo(WalkGround ground, int wanted) =>
        ShortClearances.GetValue(ground, board =>
        {
            var bounds = board.Bounds;
            return Columns.Of(board.Footprint)
                .StepsIn(within: new ColumnRect(bounds.MinX, bounds.MinZ, bounds.MaxX, bounds.MaxZ), most: wanted - 1)
                .ToDictionary(entry => entry.Key, entry => entry.Value + 1);
        });

    private static readonly ConditionalWeakTable<WalkGround, Dictionary<Column, int>> ShortClearances = new();

    /// <summary>The cheapest journey from one cell to another under <paramref name="aim"/>, or null when
    /// there is none.</summary>
    public static WalkPath? Between(WalkPlace from, WalkPlace to, WalkGround ground,
        WalkAim aim = WalkAim.Travel)
    {
        if (!ground.Passable.Contains(from) || !ground.Passable.Contains(to)) return null;
        return WalkSearches.Of(ground).Between(from, to, aim, () => Comfortable(from, to, ground));
    }

    /// <summary>The least-exposed route inside the corridor: the ribbon of cells a walk within
    /// <see cref="Detour"/> of the shortest can reach — solved again with the standoff first. The two ends
    /// are always in the ribbon, so a journey that only just connects still answers.</summary>
    private static WalkPath? Comfortable(WalkPlace from, WalkPlace to, WalkGround ground)
    {
        var outward = Field(from, ground);
        if (!outward.TryGetValue(to, out var direct)) return null;
        var homeward = Field(to, ground);

        var budget = direct.Distance + Detour;
        var ribbon = new HashSet<WalkPlace> { from, to };
        foreach (var (cell, cost) in outward)
            if (homeward.TryGetValue(cell, out var back) && cost.Distance + back.Distance <= budget)
                ribbon.Add(cell);

        var inside = ground with { Ground = Narrow(ground.Ground, ribbon), Bridgeable = Narrow(ground.Bridgeable, ribbon) };
        return new WalkSearch(WalkSearches.Of(inside), from, WalkAim.Comfort).To(to) is { } way ? new WalkPath(way.Places, Measure(way.Places, ground)) : null;
    }

    private static HashSet<WalkPlace> Narrow(IReadOnlySet<WalkPlace> set, HashSet<WalkPlace> ribbon)
        => [.. set.Where(ribbon.Contains)];

    /// <summary>What it costs to reach every place from <paramref name="from"/>, itself first; a comfort walk has no such answer.</summary>
    public static IReadOnlyDictionary<WalkPlace, WalkCost> Field(WalkPlace from, WalkGround ground,
        WalkAim aim = WalkAim.Travel)
    {
        if (aim == WalkAim.Comfort)
            throw new ArgumentOutOfRangeException(nameof(aim),
                "a comfort route is bounded by how far the journey itself is, so it is answered between two "
                + "cells rather than as a field — ask Between, or field Travel and draw the comfort route on it");

        return ground.Passable.Contains(from) ? WalkSearches.Of(ground).Field(from, aim) : new Dictionary<WalkPlace, WalkCost>();
    }

    /// <summary>Every cell a player could stand on while walking a route no more than <paramref name="slack"/>
    /// blocks longer than the shortest — the <b>ribbon</b>, not one geodesic fattened. A cell is in it when
    /// <c>d(from,cell) + d(cell,to) &lt;= d(from,to) + slack</c>, both halves measured by this walk, so the
    /// corridor and the route it surrounds are stated in one unit.
    ///
    /// <para>The difference from a dilated path is not cosmetic. One geodesic must commit to one side of a
    /// hole, so the other side reads unused however many players take it; the ribbon carries both sides, which
    /// is the whole point of a board that offers a way round. Empty where the two ends do not connect.</para>
    /// </summary>
    public static HashSet<WalkPlace> Corridor(WalkPlace from, WalkPlace to, WalkGround ground,
        int slack) => Corridor(Field(from, ground), Field(to, ground), to, slack);

    /// <summary>The same ribbon over two fields the caller already holds. A field costs a solve plus a
    /// measured route to every reachable place, and a caller asking about many pairs of the same waypoints —
    /// a coverage read walks every pair — asks for each waypoint's field once per pair it appears in. Taking
    /// the fields as arguments is what lets it be asked once per waypoint instead.</summary>
    public static HashSet<WalkPlace> Corridor(
        IReadOnlyDictionary<WalkPlace, WalkCost> outward,
        IReadOnlyDictionary<WalkPlace, WalkCost> homeward, WalkPlace to, int slack)
    {
        var ribbon = new HashSet<WalkPlace>();
        if (!outward.TryGetValue(to, out var direct)) return ribbon;

        var budget = direct.Distance + Math.Max(0, slack);
        foreach (var (place, near) in outward)
            if (homeward.TryGetValue(place, out var far) && near.Distance + far.Distance <= budget)
                ribbon.Add(place);
        return ribbon;
    }

    /// <summary>
    /// Where two sides arrive together, as <b>one seat per way across</b> — the places a player is already
    /// standing when the other side reaches them, which is an origin rather than a destination.
    ///
    /// <para>Nothing names the middle of a board, so it is derived: the places both sides reach at the same
    /// cost, within <paramref name="slack"/>, are the line they meet on. That line breaks into one stretch per
    /// way across, and each stretch answers with its <b>widest</b> cell — the crossing players use, rather
    /// than the corner where the line clips a wall. A stretch under <paramref name="floor"/> cells is the line
    /// clipping something in passing and is not a way across.</para>
    ///
    /// <para><paramref name="slack"/> and <paramref name="floor"/> are the caller's because they are stated in
    /// the caller's grid: a cell is a block at one fidelity and several at another, so a shared number would
    /// mean two different distances.</para>
    ///
    /// <para>Two sides, because that is what a middle is. A caller with one has no meeting line and a caller
    /// with four has six of them, none of which describes one crossing.</para>
    /// </summary>
    public static List<WalkPlace> Crossings(IEnumerable<WalkPlace> near, IEnumerable<WalkPlace> far,
        WalkGround ground, int slack, int floor)
    {
        var seats = new List<WalkPlace>();
        var reachNear = Cheapest(near, ground);
        var reachFar = Cheapest(far, ground);
        var meeting = new Dictionary<Column, WalkPlace>();
        foreach (var (place, fromNear) in reachNear)
            if (reachFar.TryGetValue(place, out var fromFar) && Math.Abs(fromNear - fromFar) <= slack)
                // One seat a cell: the storey the two sides meet lowest on is the one they meet on.
                if (!meeting.TryGetValue(place.Cell, out var known) || place.Y < known.Y)
                    meeting[place.Cell] = place;
        if (meeting.Count == 0) return seats;

        var clearance = Clearance(ground);
        foreach (var stretch in Columns.Of(meeting.Keys).Components())
        {
            if (stretch.Count < floor) continue;
            var seat = stretch.OrderByDescending(one => clearance.GetValueOrDefault((one.X, one.Z), 0))
                .ThenBy(one => one.Z).ThenBy(one => one.X).First();
            seats.Add(meeting[(seat.X, seat.Z)]);
        }
        return seats;
    }

    /// <summary>The cheapest walk to each place from any of <paramref name="origins"/>, in blocks — one field
    /// per origin, kept at the best each place answers.</summary>
    private static Dictionary<WalkPlace, double> Cheapest(IEnumerable<WalkPlace> origins, WalkGround ground)
    {
        var best = new Dictionary<WalkPlace, double>();
        foreach (var origin in origins)
            foreach (var (place, cost) in Field(origin, ground))
                if (cost.Distance < best.GetValueOrDefault(place, double.MaxValue)) best[place] = cost.Distance;
        return best;
    }

    /// <summary>The same ribbon with the slack stated as a share of the journey rather than in blocks — what
    /// a reader wants when the question is how far out of their way a player goes <em>relative to</em> a walk,
    /// rather than the absolute tolerance a corridor is claimed with.</summary>
    public static HashSet<WalkPlace> Corridor(WalkPlace from, WalkPlace to, WalkGround ground,
        double slack)
    {
        var outward = Field(from, ground);
        return outward.TryGetValue(to, out var direct)
            ? Corridor(from, to, ground, (int)Math.Round(direct.Distance * Math.Max(0, slack)))
            : [];
    }

    /// <summary>How far along <paramref name="route"/> each of its places lies, in blocks of run on the plan: a
    /// straight step is <see cref="Straight"/> and a diagonal one <see cref="Diagonal"/> hundredths of a cell,
    /// a cell <paramref name="blocksPerCell"/> blocks across. The climb is not in it, so a stretch's rise over
    /// its run is its grade.</summary>
    public static double[] Run(IReadOnlyList<WalkPlace> route, int blocksPerCell)
    {
        var along = new double[route.Count];
        for (var i = 1; i < route.Count; i++)
            along[i] = along[i - 1] + (route[i].X != route[i - 1].X && route[i].Z != route[i - 1].Z
                ? Diagonal : Straight) * blocksPerCell / 100.0;
        return along;
    }

    /// <summary>What a journey along <paramref name="route"/> costs. The one place the four answers are
    /// defined: the solve orders routes, and this says what the ordered one is worth, so a route read back
    /// from a picture and a route the solver chose are priced by the same code.</summary>
    public static WalkCost Measure(IReadOnlyList<WalkPlace> route, WalkGround ground)
    {
        if (route.Count == 0) return default;

        var tally = Tally.Start(route[0], ground);
        for (var i = 1; i < route.Count; i++) tally = tally.Then(route[i - 1], route[i], ground);
        return tally.Cost(ground);
    }

    /// <summary>A route's cost as it is walked: the distance still in hundredths of a cell, so it is rounded
    /// once, at the end, however many steps it was summed over.</summary>
    private readonly record struct Tally(int Hundredths, int Blocks, int Drops, int WorstDrop)
    {
        public static Tally Start(WalkPlace place, WalkGround ground) => new(0, StandingBlocks(place, ground), 0, 0);

        /// <summary>This tally, one step further — from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public Tally Then(WalkPlace from, WalkPlace to, WalkGround ground)
        {
            var step = StepBetween(from, to, ground);
            var (drops, worst) = step.Fall > Step.MaxSafeFall
                ? (Drops + 1, Math.Max(WorstDrop, step.Fall))
                : (Drops, WorstDrop);
            return new Tally(Hundredths + step.Hundredths, Blocks + StandingBlocks(to, ground) + step.Blocks,
                drops, worst);
        }

        public WalkCost Cost(WalkGround ground)
            => new((int)Math.Round(Hundredths * ground.BlocksPerCell / 100.0), Blocks, Drops, WorstDrop);
    }

    private static WalkStep StepBetween(WalkPlace from, WalkPlace to, WalkGround ground)
    {
        var diagonal = from.X != to.X && from.Z != to.Z;
        return StepOf(from, to, ground)
            ?? new WalkStep(to, diagonal, diagonal ? Diagonal : Straight, Math.Max(0, to.Y - from.Y), Math.Max(0, from.Y - to.Y));
    }

    /// <summary>The blocks a player places to arrive at each place of a route, at the first those to stand there.</summary>
    public static IReadOnlyList<int> Placed(IReadOnlyList<WalkPlace> route, WalkGround ground) =>
    [
        .. route.Select((place, index) => StandingBlocks(place, ground) + (index == 0 ? 0 : StepBetween(route[index - 1], place, ground).Blocks)),
    ];

    /// <summary>The blocks placed to stand in a place: one where it is bridged and holds no ground, else none.</summary>
    internal static int StandingBlocks(WalkPlace place, WalkGround ground)
        => ground.Ground.Contains(place) ? 0 : ground.Bridgeable.Contains(place) ? 1 : 0;
}
