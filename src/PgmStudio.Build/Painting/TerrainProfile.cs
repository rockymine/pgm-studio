using PgmStudio.Geom;
using PgmStudio.Geom.Algorithms;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;

namespace PgmStudio.Build.Painting;

/// <summary>The theme-agnostic geometric facts of one paintable terrain column.
/// Three nested edge tests, widest last: <see
/// cref="VoidEdge"/> fires only where the column borders the void — the landmass's true outside; <see
/// cref="OpenEdge"/> adds a lower neighbour, so any drop counts (the base rim); <see cref="ClosedEdge"/> adds
/// every other plateau boundary (a structure, or a different plateau at the same height). A staircase of
/// stacked plateaus is open-edged and closed-edged all the way up its treads, and void-edged only at its outer
/// face, which is the distinction a rim mode picks between. <see cref="VoidDrop"/>/<see cref="TerrainDrop"/> are
/// the shallowest exposed drop's floor Y toward the void / toward lower terrain, or -1 when there is none — the
/// wall's lower bound, split so the terrain-face toggle can take the void one alone. <see cref="PerimeterArc"/> is the
/// column's arc index along its landmass's outer void-facing perimeter (0-based around the loop), or -1 when the
/// column is not on an outer boundary — what a wall-run pattern reads to wrap the perimeter. <para><see
/// cref="Inset"/> is the axis running the other way, measured in the same pass: how far <em>in</em> from the
/// void-facing edge the column stands, 0 on the edge itself and -1 off the footprint. The arc says how far
/// <em>round</em> the edge a cell sits and the inset how far in from it, which is the pair a band can be read
/// along in either direction. <b>The walk crosses an elevation step</b> — it runs over the whole footprint, so a
/// staircase of plateaus gets one set of bands running across the treads and up the hill rather than a set per
/// tread. That is the author's call, made so the reading stays available on ground that is not flat; on flat
/// ground, which is what the concept is reached for most of the time, the two readings coincide anyway. Nothing
/// paints from it yet.</para>
/// <para><b>Slope</b> — How steeply the surface is inclined here, in whole degrees from level, 0..89. Horn's
/// 3×3 gradient over the surface tops <see cref="TerrainProfile.SlopeWindow"/> cells either side: level ground
/// is 0, a ramp climbing one block a cell is 45, and the lip of a six-block face is 56. A sustained slope reads
/// the same angle at any window; what the window decides is how much of an isolated one-block contour survives,
/// which on ground quantised to whole blocks is the whole of the noise. It is a fact about the <em>surface</em>
/// and not about the column,
/// which is what a face's own blocks already have a bucket for — a 45° hillside has no exposed riser at all,
/// so nothing but this tells it apart from a meadow. A neighbour off the footprint or carrying a structure is
/// read as level with the cell itself, so a coastline and the ground beside a building are not steep by
/// arithmetic.</para>
/// <para><b>Base</b> — The lowest course the column's bands run from. Zero for terrain, whose bands start at the
/// bedrock floor; a thing's own floor where the column belongs to one, because a sculpture flying at y24 has
/// no bedrock course and no fill reaching down to one — its span is what it is made of and the column under it is
/// somebody else's.</para>
/// <para><b>Structure</b> — Whether the column's <em>top</em> course is a stamp rather than stone. It says
/// nothing about the courses under it, which are ground and are painted like ground; what it answers is a
/// question about the surface, for a caller reading what a board shows from above.</para>
/// <para><b>Covered</b> — Whether something already rests directly on the column's top course: another layer's
/// stone standing on this ground, or a stamp set down on it. A covered course is not open ground, so it takes
/// no surface or rim, and it bounds its neighbours the way a structure does.</para></summary>
public readonly record struct ColumnProfile(
    int SurfaceTop, bool VoidEdge, bool OpenEdge, bool ClosedEdge, int VoidDrop, int TerrainDrop,
    int PerimeterArc = -1, int PerimeterTurn = 0, int PerimeterRun = 0, int Inset = -1, int Base = 0,
    int Slope = 0, bool Structure = false, bool Covered = false);

/// <summary>
/// The shared core of terrain painting: classifies every
/// stone column of a finished world into <see cref="ColumnProfile"/> facts, reading nothing but the world and
/// the per-cell surface top. Because it runs on the <em>finished</em> world, consulting the stamps is free —
/// a column whose top block is not stone carries a structure (a room plateau, a bedrock approach wall, an
/// objective) and is read as a height-bearing, face-sealing neighbour. That is a fact about its
/// <em>top</em> course: the stone under a stamp is ground and is classified like ground, and what keeps the
/// stamp itself unpainted is the stone-only rule at the block. Pure and theme-agnostic, so the same
/// profile serves every theme, scope and pattern.
/// </summary>
public sealed class TerrainProfile
{
    /// <summary>Everything the classifier asks about one cell, answered by a single lookup. Kept together
    /// because the pass reads a dozen neighbours per cell and the lookups, not the work between them, are the
    /// cost: held as three separate tables this was three or four hashes of the same coordinate pair per
    /// neighbour.</summary>
    private readonly record struct CellFacts(int Top, bool IsStructure, int Plateau, bool Covered);

    private readonly Dictionary<(int, int), CellFacts> _facts;
    private readonly Dictionary<(int, int), int> _perimeterArc = [];
    private readonly Dictionary<(int, int), int> _perimeterTurn = [];
    private readonly Dictionary<(int, int), int> _perimeterRun = [];
    private readonly Dictionary<(int, int), int> _inset = [];
    private readonly Dictionary<(int, int), ColumnProfile> _columns = [];

    private readonly IReadOnlyDictionary<(int X, int Z), int>? _base;

    /// <summary>This surface averaged round each column — the datum a height stack that follows the ground
    /// reads. Built on the first question, so a board nothing follows pays nothing for it.</summary>
    public SmoothedGround Ground { get; }
    private readonly int _slopeWindow;

    /// <summary>How far either side of a column the gradient is measured, in cells. <b>Two, because a
    /// gentle slope in a voxel world is a staircase.</b> A surface falling one block every four cells is four
    /// flat treads and a one-block riser, and a window one cell wide reads each riser on its own — 27 degrees
    /// on the riser, nothing on the treads — so a uniform gentle grade comes out speckled with whatever the
    /// theme paints at 27. Widening the window reads the grade instead of the stair.
    ///
    /// <para>The arithmetic sets the number from both ends. A <em>sustained</em> slope reads its true angle at
    /// every radius — one block per four cells is 14 degrees at 1, 2, 3 and 4 — so widening costs a real
    /// slope nothing. What it costs is a face: the lip of a six-block drop reads 72 degrees at radius 1, 56 at
    /// 2, and 45 at 3, where it can no longer be told from a walkable ramp. An isolated one-block contour, the
    /// thing being suppressed, falls 27 → 14 → 9.5. Two is where the contour is already under any threshold an
    /// author would set and the face is still unmistakably a face.</para></summary>
    public const int SlopeWindow = SurfaceGradient.Window;

    /// <summary><b>floorAt</b> is where each column's bands start, for a pass over a thing rather than over
    /// terrain. Absent, every column starts at the bedrock course, which is what ground is.
    /// <b>slopeWindow</b> is how far either side the gradient is read (<see cref="SlopeWindow"/>).</summary>
    public TerrainProfile(VoxelWorld world, IReadOnlyDictionary<(int X, int Z), int> surfaceTop,
                          IReadOnlyDictionary<(int X, int Z), int>? floorAt = null,
                          int slopeWindow = SlopeWindow)
    {
        _base = floorAt;
        Ground = new SmoothedGround(surfaceTop);
        _slopeWindow = Math.Max(1, slopeWindow);
        // A column carries a structure when its surface block is not stone — a stamp's bedrock/wool/obsidian
        // sits there, or the column is a bare bedrock course.
        var structures = new HashSet<(int, int)>();
        foreach (var (cell, top) in surfaceTop)
            if (top <= 1 || world.GetBlock(cell.X, top - 1, cell.Z).Id != Blocks.Stone) structures.Add(cell);

        var plateaus = LabelPlateaus(surfaceTop);

        // A column is covered when the course over its top holds a whole block or a liquid. The painter runs
        // after every stamp and before the dressing, and paints thing layers first and then the stack from the
        // bottom up, so what rests there is a stamp, a higher layer's ground or a thing's finished block —
        // never a tree or a house, which are placed after it. A ladder, a cactus or a dust line stands on the
        // ground without hiding it, so the ground under one keeps its own top.
        _facts = new Dictionary<(int, int), CellFacts>(surfaceTop.Count);
        foreach (var (cell, top) in surfaceTop)
        {
            var structure = structures.Contains(cell);
            var covered = !structure && top < VoxelWorld.MaxHeight
                          && Covers(world.GetBlock(cell.X, top, cell.Z).Id);
            _facts[cell] = new CellFacts(top, structure, plateaus[cell], covered);
        }

        LabelPerimeter(surfaceTop.Keys);

        // How far in from the void-facing edge each column stands, over the *whole* footprint — the same set
        // the perimeter is traced over, so the two axes are measured against one landmass. Running it over the
        // footprint rather than over one plateau is what carries the count across an elevation step and across
        // a stamped structure, which is the author's reading: bands run up a staircase rather than restarting
        // on every tread.
        foreach (var (cell, step) in Geom.Columns.Of(surfaceTop.Keys.Select(column => (Column)column)).StepsIn(Neighbours.Eight)) _inset[cell] = step;

        foreach (var (cell, facts) in _facts)
            _columns[cell] = Classify(cell.Item1, cell.Item2, facts);
    }

    /// <summary>Whether a block over a column's top takes the column's top course from it: a whole block does,
    /// and so does a liquid, which stands on a bed rather than on open ground.</summary>
    private static bool Covers(int blockId) => BlockRoles.IsFullCube(blockId) || BlockRoles.IsLiquid(blockId);

    /// <summary>Every column of the footprint with its facts — what the band resolver consumes. A column
    /// carrying a stamp is among them: its bands are resolved like any other and the stone-only rule decides,
    /// course by course, that the stamp stays and the ground under it is painted.</summary>
    public IEnumerable<((int X, int Z) Cell, ColumnProfile Profile)> Columns()
        => _columns.Select(kv => (kv.Key, kv.Value));

    /// <summary>One cell's facts, or false where the cell is off the footprint. For a caller that walks the
    /// footprint itself; <see cref="ColumnProfile.Structure"/> says whether the top course is a stamp.</summary>
    public bool TryGetColumn((int X, int Z) cell, out ColumnProfile column) => _columns.TryGetValue(cell, out column);

    private ColumnProfile Classify(int x, int z, CellFacts self)
    {
        bool voidEdge = false, openEdge = false, closedEdge = false;
        foreach (var (dx, dz) in Column.Steps(Neighbours.Eight))
        {
            // Off the footprint is the void, and the void is an edge under every test — it is the only one a
            // plateau standing on other plateaus never has.
            if (!_facts.TryGetValue((x + dx, z + dz), out var n)) { voidEdge = true; openEdge = true; closedEdge = true; continue; }
            if (n.IsStructure || n.Covered) { closedEdge = true; continue; }
            if (n.Top < self.Top) openEdge = true;                   // a drop — base rim + wall
            if (n.Plateau != self.Plateau) closedEdge = true;         // any plateau boundary — closed rim
        }

        // Wall lower bound: the shallowest orthogonal drop's floor. Void drops to the bedrock course (Y=1);
        // a terrain drop stops at the lower neighbour's surface. Structures are never a drop.
        int voidDrop = -1, terrainDrop = -1;
        foreach (var (dx, dz) in Column.Steps(Neighbours.Four))
        {
            if (!_facts.TryGetValue((x + dx, z + dz), out var n)) { voidDrop = 1; continue; }
            if (n.IsStructure || n.Covered) continue;
            if (n.Top < self.Top) terrainDrop = terrainDrop < 0 ? n.Top : Math.Min(terrainDrop, n.Top);
        }
        return new ColumnProfile(self.Top, voidEdge, openEdge, closedEdge, voidDrop, terrainDrop,
            _perimeterArc.GetValueOrDefault((x, z), -1),
            _perimeterTurn.GetValueOrDefault((x, z), 0),
            _perimeterRun.GetValueOrDefault((x, z), 0),
            _inset.GetValueOrDefault((x, z), -1),
            _base?.GetValueOrDefault((x, z), 0) ?? 0,
            Slope(x, z, self), self.IsStructure, self.Covered);
    }

    /// <summary>How steeply the surface is inclined at one cell, in whole degrees from level. Horn's 3×3
    /// gradient — the two central differences taken with the 1-2-1 weighting that reads the diagonals at half
    /// the weight of the orthogonals — so the answer is the inclination of the plane that best fits the nine
    /// tops rather than the sharpest single step. A ramp climbing one block a cell answers 45 exactly; the lip
    /// of a face answers half of it, which is the transition a mask wants to catch on both sides of an edge.
    ///
    /// <para>A neighbour that is off the footprint or carries a structure is read as level with the cell
    /// itself. The void is not a slope — a coastline is flat ground that stops — and a building's roof is not
    /// the terrain's gradient, which is the same exclusion <see cref="Classify"/>'s drop test makes.</para>
    /// </summary>
    private int Slope(int x, int z, CellFacts self)
    {
        int TopAt(int dx, int dz) => _facts.TryGetValue((x + dx, z + dz), out var n) && !n.IsStructure ? n.Top : self.Top;
        var degrees = SlopeAt(TopAt, _slopeWindow);
        if (degrees >= LedgeFace || degrees <= LedgeTread) return degrees;
        var level = (TopAt(1, 0) == self.Top ? 1 : 0) + (TopAt(-1, 0) == self.Top ? 1 : 0)
                    + (TopAt(0, 1) == self.Top ? 1 : 0) + (TopAt(0, -1) == self.Top ? 1 : 0);
        return level >= 3 ? LedgeTread : degrees;
    }

    /// <summary>The steepest a ledge reads: a cell level with three of its four neighbours is a tread, whatever
    /// the gradient over the risers around it says, so a terrace keeps its turf.</summary>
    public const int LedgeTread = 30;

    /// <summary>From this steepness a cell reads as the face it lies in, level neighbours or not.</summary>
    public const int LedgeFace = 60;

    /// <summary>How steeply a surface is inclined at one cell, given the tops around it —
    /// <see cref="SurfaceGradient.Degrees(Func{int, int, int}, int)"/>, held in the leaf every reader of it
    /// reaches so the paint, the read-back and the rule that measures how much of a board is level cannot
    /// answer differently about the same ground.</summary>
    public static int SlopeAt(Func<int, int, int> topAt, int window = SlopeWindow)
        => SurfaceGradient.Degrees(topAt, window);

    /// <summary>The same reading taken over a bare surface map, for a caller holding one and no world — a
    /// read-back of a board that has already been painted, where the stone test <see cref="TerrainProfile"/>
    /// tells a structure by is no longer true of anything.</summary>
    public static int SlopeAt(IReadOnlyDictionary<(int X, int Z), int> surfaceTop, int x, int z,
                              int window = SlopeWindow)
        => SurfaceGradient.Degrees(surfaceTop, x, z, window);

    // 4-connected components of equal surface top over the whole footprint (structures included, so a plateau
    // boundary is seen from the terrain side). Ids are used only for equality, so any consistent numbering does.
    private static Dictionary<(int, int), int> LabelPlateaus(IReadOnlyDictionary<(int X, int Z), int> surfaceTop)
    {
        var plateaus = new Dictionary<(int, int), int>(surfaceTop.Count);
        var components = Geom.Columns.Of(surfaceTop.Keys.Select(cell => (Column)cell)).Components(
            joins: (here, beside) => surfaceTop[here] == surfaceTop[beside]);
        for (var id = 0; id < components.Count; id++)
            foreach (var cell in components[id]) plateaus[cell] = id;
        return plateaus;
    }

    // The outer void-facing perimeter: split the footprint into connected landmasses (4-connected, all
    // elevations — a structure is solid ground here so the outline stays whole) and Moore-trace each one's outer
    // boundary, numbering its boundary cells 0..n-1 around the loop. A wall-run reads this arc so its stripes
    // wrap the whole perimeter continuously, corners included. Interior cells and internal elevation steps (which
    // face lower terrain, not void) are on no outer boundary and keep -1.
    private void LabelPerimeter(IEnumerable<(int X, int Z)> footprint)
    {
        foreach (var landmass in Geom.Columns.Of(footprint.Select(cell => (Column)cell)).Components())
        {
            var ring = GridBoundary.TracePerimeter(landmass.Select(cell => (cell.X, cell.Z)));
            foreach (var (cell, arc) in ring) _perimeterArc[cell] = arc;
            foreach (var (cell, turn) in GridBoundary.Turns(ring, GridBoundary.CornerWindow))
                _perimeterTurn[cell] = (int)Math.Round(turn);
            // Which way the face is going as well as how sharply it bends — what a block with a direction of
            // its own is laid along, measured over the same window so the two agree about the same stretch.
            foreach (var (cell, run) in GridBoundary.Runs(ring, GridBoundary.CornerWindow))
                _perimeterRun[cell] = run;
        }
    }
}
