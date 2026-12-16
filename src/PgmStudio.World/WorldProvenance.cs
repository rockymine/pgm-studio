using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>
/// Which build pass claimed a column, last: the ground, or the kind of the thing that claimed it
/// (<see cref="ThingKinds"/>), whose id the claim's owner carries. <see cref="Ground"/> is the rasterizer's own
/// terrain, whatever the painter later finishes it with. <see cref="Structure"/> is a game piece the build stamps
/// or derives: a wool room, a spawn room, a wall, an objective, a dressing-placed building, an enclosure.
/// <see cref="Prop"/> is a thing the dressing pass grows from its variables, a tree, a boulder, flora, a path, a
/// fluid's bed, which is placed rather than built and must not read as a building. <see cref="Schematic"/> is a
/// fixed block body: a hand-built schematic the dressing pass places, or a thing drawn out of layers that states
/// that kind.
///
/// <para>A thing drawn out of layers stands wherever it was drawn, over water or thirty blocks up, and its columns
/// are the rasterizer's, so without a claim of its own a balloon would read as the field under it. The claim
/// is what separates the two and what lets a picture isolate one kind of thing over the terrain.</para>
///
/// <para>The numbers are what the build record's file stores, so each pass keeps its own.</para>
/// </summary>
public enum ProvenancePass { Ground = 0, Structure = 1, Schematic = 2, Prop = 3 }

/// <summary>The pass a thing of each kind claims its columns as.</summary>
public static class ProvenancePasses
{
    /// <summary>The pass a thing of <paramref name="kind"/> claims, a schematic for a word no kind is.</summary>
    public static ProvenancePass Of(string? kind) => kind switch
    {
        ThingKinds.Structure => ProvenancePass.Structure,
        ThingKinds.Prop => ProvenancePass.Prop,
        _ => ProvenancePass.Schematic,
    };
}

/// <summary>One run of courses the paint stage laid in a column: the lowest and the highest course, the band they
/// fell in, and whether the column's paint rule laid them over that band's own material.</summary>
public readonly record struct PaintedCourses(int Floor, int TopCourse, TerrainBucket Band, bool Ruled);

/// <summary>What the paint stage decided for one column of one layer: the theme whose band stack painted it, the
/// paint rule that met it, or null where none did, and the courses it laid, bottom first, each run with its band.
/// The paint stage's step in the build record (<see cref="BuildStep"/>) holds which of those courses it wrote;
/// this is what chose them.</summary>
public sealed record ProvenancePaint(string Theme, string? Rule, IReadOnlyList<PaintedCourses> Courses)
{
    /// <summary>The band the column's top course fell in.</summary>
    public TerrainBucket Surface => Courses[^1].Band;

    /// <summary>Two decisions are one where their theme, rule and every run of courses agree.</summary>
    public bool Equals(ProvenancePaint? other) =>
        other is not null && Theme == other.Theme && Rule == other.Rule && Courses.SequenceEqual(other.Courses);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Theme);
        hash.Add(Rule);
        foreach (var run in Courses) hash.Add(run);
        return hash.ToHashCode();
    }

    /// <summary>The run holding course <paramref name="y"/>, or null where the paint decided none there.</summary>
    public PaintedCourses? At(int y)
    {
        foreach (var run in Courses)
            if (y >= run.Floor && y <= run.TopCourse) return run;
        return null;
    }
}

/// <summary>What laid one block: the step of the build record whose courses hold it, last in build order, and where
/// that step is the paint, the layer and the decision that chose the block.</summary>
/// <param name="Step">The step that laid the block.</param>
/// <param name="Layer">The layer whose paint chose the block, or null for a step other than the paint.</param>
/// <param name="Paint">The paint decision for the block's column on <paramref name="Layer"/>.</param>
/// <param name="Courses">The run of <paramref name="Paint"/> holding the block.</param>
public sealed record LaidBy(BuildStep Step, string? Layer = null, ProvenancePaint? Paint = null,
                               PaintedCourses? Courses = null)
{
    /// <summary>The step and what chose the block, in one line: the stage, the thing and part that laid it, and
    /// for the paint the layer, theme, band and rule.</summary>
    public override string ToString()
    {
        var said = Step.Named;
        if (Paint is not null && Courses is { } courses)
            said += $": {Layer} {Paint.Theme} {courses.Band.ToString().ToLowerInvariant()}"
                    + (courses.Ruled && Paint.Rule is { } rule ? $" rule {rule}" : "");
        return said;
    }
}

/// <summary>One image of a stroke as the props stage laid it: the cells its centreline runs through from one end to
/// the other, and the courses it paved that still carry its block when the stage ends, in order along the
/// stroke. A course a later prop wrote over — a house's floor, a boulder's foot — is that prop's and is not
/// here.</summary>
public sealed record ProvenanceRoute(
    StampId Owner, bool ClaimsGround, IReadOnlyList<(int X, int Z)> Line, IReadOnlyList<(int X, int Y, int Z)> Paved)
{
    /// <summary>Where the stroke starts: the first cell of its line.</summary>
    public (int X, int Z) From => Line[0];

    /// <summary>Where the stroke ends: the last cell of its line.</summary>
    public (int X, int Z) To => Line[^1];
}

/// <summary>One block of a prop that did not land: where it would have stood, the block the prop wanted there, and
/// the block that stood there instead.</summary>
/// <param name="Owner">The prop image that wanted the block.</param>
/// <param name="X">The block's x.</param>
/// <param name="Y">The block's course.</param>
/// <param name="Z">The block's z.</param>
/// <param name="Wanted">The block id the prop states there.</param>
/// <param name="Stood">The block id that stood there when the prop was placed.</param>
public sealed record ProvenanceClip(StampId Owner, int X, int Y, int Z, int Wanted, int Stood);

/// <summary>
/// Which pass claimed each column of a world the studio built, and — for a <see cref="ProvenancePass.Structure"/>
/// claim — which stamped thing did the claiming, recorded beside the voxels because a block carries no
/// provenance byte of its own.
///
/// <para><b>Each claim is a step's.</b> A column is claimed while a step of the build record is being recorded, and
/// the step holds it (<see cref="BuildStep.Claims"/>); the last claim of a column is the latest step's that claimed
/// it, which is what <see cref="PassAt"/> and <see cref="OwnerAt"/> answer.</para>
///
/// <para><b>Composited in placement order.</b> The rasterizer claims every column it lays as <see
/// cref="ProvenancePass.Ground"/> first; every stamp that follows — a wool room, a spawn room,
/// a wall, an iron cube, a redstone line, a destroyable, a core, a dressing-placed building — claims its own
/// footprint as <see cref="ProvenancePass.Structure"/> over it. A later claim always overwrites an earlier
/// one, so the final answer at a column is whichever pass claimed it last, exactly the reading
/// <c>docs/tools/mapgen-review.md</c> asks for: a stone-brick plaza the painter finishes
/// stays <see cref="ProvenancePass.Ground"/> because nothing after the rasterizer claims it, and a
/// stone-brick cottage on that same plaza is <see cref="ProvenancePass.Structure"/> because the house
/// stamp claims its footprint afterwards — two different things because two different passes put them
/// there, whatever they are made of.</para>
///
/// <para><b>The owner is the claim's identity, not its material.</b> Two houses that genuinely touch — a
/// terrace, a shared wall — are two different claims even where their columns are neighbours, because the
/// pass that stamps each one already knows which thing it is stamping: a dressing prop carries its own
/// <c>Id</c>, a wool room belongs to a room, a spawn to a team, a destroyable to its marker. Recording that
/// alongside the pass is what lets a reader (the structure finder) tell two abutting
/// buildings apart by grouping on the owner rather than by flooding across every contiguous claimed column,
/// which cannot distinguish them at all. A null owner is every <see cref="ProvenancePass.Ground"/> claim —
/// the terrain is not a "thing" a render would ever need to tell apart from the terrain beside it — and is
/// also what an unidentified claim degrades to: cells sharing it are read as one claim, so a pass with
/// something to distinguish always gives it a real <see cref="StampId"/>.</para>
///
/// <para><b>The id says which image of which unit, not merely which entry.</b> A stamp and its own mirror
/// carry the same <see cref="StampId.Identity"/> and differ only in <see cref="StampId.Image"/>, so a reader
/// pairs the two halves of a board by asking rather than by matching cell sets geometrically and hoping.</para>
///
/// <para>A world the studio only <em>scanned</em> carries no provenance at all: nothing recorded what placed
/// its blocks, so a renderer falls back to the material estimate (<c>RenderCategories.Of</c>)
/// and says so rather than pretending to a certainty it does not have.</para>
/// </summary>
public sealed class WorldProvenance
{
    private readonly Dictionary<(int X, int Z), ColumnClaim> _claims = [];
    private Dictionary<(int X, int Z), List<(ColumnClaim Claim, bool Fill)>> _open = [];
    private readonly Dictionary<(string Layer, int X, int Z), ColumnClaim> _holders = [];
    private readonly Dictionary<StampId, (ProvenancePass Pass, IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Spans)> _aloftOwned = [];
    private Dictionary<(string Layer, int X, int Z), ColumnClaim> _openHolds = [];
    private readonly Dictionary<(int X, int Z), List<ColumnClaim>> _stack = [];
    private readonly List<BuildStep> _steps = [];
    private readonly Dictionary<string, Dictionary<(int X, int Z), ProvenancePaint>> _paint = [];
    private readonly List<ProvenanceRoute> _routes = [];
    private readonly List<ProvenanceClip> _clips = [];

    /// <summary>Record what the paint stage decided for a column of a layer. A layer painted twice at one column
    /// keeps the later answer.</summary>
    public void Paint(string layer, int x, int z, ProvenancePaint paint)
    {
        if (!_paint.TryGetValue(layer, out var cells)) _paint[layer] = cells = [];
        cells[(x, z)] = paint;
    }

    /// <summary>What the paint stage decided for a column of a layer, or null where it painted none.</summary>
    public ProvenancePaint? PaintAt(string layer, int x, int z) =>
        _paint.TryGetValue(layer, out var cells) && cells.TryGetValue((x, z), out var paint) ? paint : null;

    /// <summary>Every layer the paint stage painted, each with what it decided per column.</summary>
    public IReadOnlyDictionary<string, Dictionary<(int X, int Z), ProvenancePaint>> Painted => _paint;

    /// <summary>Record one image of a stroke the props stage laid.</summary>
    public void AddRoute(ProvenanceRoute route) => _routes.Add(route);

    /// <summary>Every stroke image the props stage laid, in the order it laid them.</summary>
    public IReadOnlyList<ProvenanceRoute> Routes => _routes;

    /// <summary>Record a block a prop did not land.</summary>
    public void AddClip(ProvenanceClip clip) => _clips.Add(clip);

    /// <summary>Every block a clipped prop did not land, in the order the props stage met them.</summary>
    public IReadOnlyList<ProvenanceClip> Clips => _clips;
    private readonly Dictionary<(int X, int Z), (int Floor, int TopCourse)> _aloft = [];

    /// <summary>Record what one step of the build wrote, and close it: the columns claimed since the step before it
    /// was added are the step's claims (<see cref="BuildStep.Claims"/>), over any it already carries. Steps are kept
    /// in the order they are added, which is the order the build ran them.</summary>
    public void AddStep(BuildStep step)
    {
        foreach (var (cell, stack) in step.Stacks)
            foreach (var claim in stack) Index(cell, claim);
        foreach (var (cell, claim) in step.Holds) _holders[cell] = claim;
        if (_open.Count > 0)
        {
            var stacks = new Dictionary<(int X, int Z), IReadOnlyList<ColumnClaim>>(step.Stacks);
            foreach (var (cell, open) in _open)
            {
                var filled = open.Select(made => made.Fill && made.Claim.Courses is null && step.Courses.TryGetValue(cell, out var span)
                    ? made.Claim with { Courses = CourseSet.Span(span.Floor, span.TopCourse) } : made.Claim).ToList();
                var stacked = _stack[cell];
                stacked.RemoveRange(stacked.Count - filled.Count, filled.Count);
                stacked.AddRange(filled);
                _claims[cell] = stacked[^1];
                stacks[cell] = stacks.TryGetValue(cell, out var carried) ? [.. carried, .. filled] : filled;
            }
            step = step with { Stacks = stacks };
            _open = [];
        }
        if (_openHolds.Count > 0)
        {
            var holds = new Dictionary<(string Layer, int X, int Z), ColumnClaim>(step.Holds);
            foreach (var (cell, claim) in _openHolds) holds[cell] = claim;
            step = step with { Holds = holds };
            _openHolds = [];
        }
        _steps.Add(step);
    }

    /// <summary>Record that <paramref name="owner"/> holds a column of a layer's ground for the open step, taking it from any earlier holder.</summary>
    public void Hold(string? layer, int x, int z, ProvenancePass pass, StampId owner)
    {
        var claim = new ColumnClaim(pass, owner);
        _holders[(layer ?? "", x, z)] = claim;
        _openHolds[(layer ?? "", x, z)] = claim;
    }

    /// <summary>The thing holding a column of a layer's ground, or null where nothing holds it.</summary>
    public ColumnClaim? HolderAt(string? layer, int x, int z) =>
        _holders.TryGetValue((layer ?? "", x, z), out var claim) ? claim : null;

    /// <summary>What laid the block at <paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>: the last step
    /// in build order whose courses at the column hold <paramref name="y"/>, and where that step is the paint, what
    /// the paint decided there, read off the first layer painted whose courses hold it. Null where no step set a
    /// block at that course. A step's courses run from its lowest to its highest in a column, so a course
    /// between two it set is read as its. <paramref name="pastPaint"/> leaves the paint out and answers the step
    /// that made the block's shape, which the paint only finishes; null then where only the paint set it.</summary>
    public LaidBy? LaidAt(int x, int y, int z, bool pastPaint = false)
    {
        for (var index = _steps.Count - 1; index >= 0; index--)
        {
            var step = _steps[index];
            if (pastPaint && step.Kind == BuildStepKinds.Paint) continue;
            if (!step.Courses.TryGetValue((x, z), out var span) || y < span.Floor || y > span.TopCourse) continue;
            if (step.Kind != BuildStepKinds.Paint) return new LaidBy(step);
            foreach (var (layer, cells) in _paint)
                if (cells.TryGetValue((x, z), out var paint) && paint.At(y) is { } courses)
                    return new LaidBy(step, layer, paint, courses);
            return new LaidBy(step);
        }
        return null;
    }

    /// <summary>Every column one thing claimed last, every image of it, by its owner's family and unit.</summary>
    public IEnumerable<(int X, int Z)> ColumnsOf((string Kind, string Unit) thing) =>
        _claims.Where(entry => entry.Value.Owner?.Identity == thing).Select(entry => entry.Key);

    /// <summary>Every stage the build recorded, in build order — what a later stage, a check or a render reads
    /// to know which stage laid which courses of a column, where the column claims answer only who claimed it
    /// last.</summary>
    public IReadOnlyList<BuildStep> Steps => _steps;

    /// <summary>Claim one column for the open step, owning the courses the step writes there; a null owner is the terrain.</summary>
    public void Claim(int x, int z, ProvenancePass pass, StampId? owner = null) => Set((x, z), new ColumnClaim(pass, owner), fill: true);

    /// <summary>Claim every column in a set, cheaper to call at a stamp site than looping by hand.</summary>
    public void Claim(IEnumerable<(int X, int Z)> cells, ProvenancePass pass, StampId? owner = null)
    {
        foreach (var cell in cells) Set(cell, new ColumnClaim(pass, owner), fill: true);
    }

    /// <summary>Claim the courses a thing owns in each column, or the column with no courses where it wrote nothing there.</summary>
    public void Claim(IEnumerable<(int X, int Z)> cells, IReadOnlyDictionary<(int X, int Z), CourseSet> courses,
                      ProvenancePass pass, StampId owner, string? part = null)
    {
        foreach (var cell in cells)
            Set(cell, new ColumnClaim(pass, owner, courses.TryGetValue(cell, out var owned) ? owned : null, part), fill: false);
    }

    /// <summary>The courses <paramref name="owner"/> claimed for <paramref name="part"/>, column by column, over every step.</summary>
    public IReadOnlyDictionary<(int X, int Z), CourseSet> PartOf(StampId owner, string part)
    {
        var courses = new Dictionary<(int X, int Z), CourseSet>();
        foreach (var (cell, stack) in _stack)
            foreach (var claim in stack)
                if (claim.Owner == owner && claim.Part == part && claim.Courses is { } owned)
                    courses[cell] = courses.TryGetValue(cell, out var held) ? held.Union(owned) : owned;
        return courses;
    }

    /// <summary>Claim every column in an inclusive rectangle — the shape almost every stamp's footprint
    /// already is.</summary>
    public void ClaimRect(int minX, int minZ, int maxX, int maxZ, ProvenancePass pass, StampId? owner = null)
    {
        for (var z = minZ; z <= maxZ; z++)
        for (var x = minX; x <= maxX; x++)
            Set((x, z), new ColumnClaim(pass, owner), fill: true);
    }

    private void Set((int X, int Z) cell, ColumnClaim claim, bool fill)
    {
        Index(cell, claim);
        if (!_open.TryGetValue(cell, out var open)) _open[cell] = open = [];
        open.Add((claim, fill));
    }

    private void Index((int X, int Z) cell, ColumnClaim claim)
    {
        if (!_stack.TryGetValue(cell, out var stack)) _stack[cell] = stack = [];
        stack.Add(claim);
        _claims[cell] = claim;
    }

    /// <summary>The pass that claimed a column last, or null when nothing ever claimed it — a hole in the
    /// rasterized ground, or (for a scanned world) provenance that was never recorded at all.</summary>
    public ProvenancePass? PassAt(int x, int z) => _claims.TryGetValue((x, z), out var claim) ? claim.Pass : null;

    /// <summary>The stamp that claimed a column last, or null both when nothing ever claimed it and when what
    /// claimed it had no id — the terrain always, and a stamp that identified nothing. Ask
    /// <see cref="PassAt"/> to tell the two apart.</summary>
    public StampId? OwnerAt(int x, int z) => _claims.TryGetValue((x, z), out var claim) ? claim.Owner : null;

    /// <summary>Every identified owner a column has held, in claim order, each once per unbroken run.</summary>
    public IEnumerable<(ProvenancePass Pass, StampId Owner)> HeldAt(int x, int z)
    {
        if (!_stack.TryGetValue((x, z), out var stack)) yield break;
        StampId? previous = null;
        foreach (var claim in stack)
            if (claim.Owner is { } owner && owner != previous)
            {
                previous = owner;
                yield return (claim.Pass, owner);
            }
    }

    /// <summary>Whether a prop that stands as a volume of its own claimed a column last — a <c>tree</c> or a
    /// <c>boulder</c>, as against a path, a fluid's bed or a bed of flora, which are laid on or into the
    /// ground rather than standing on it. What stands above the terrain in such a column is the prop's.</summary>
    public bool PropVolumeAt(int x, int z) =>
        _claims.TryGetValue((x, z), out var claim)
        && claim is { Pass: ProvenancePass.Prop, Owner.Kind: "tree" or "boulder" };

    /// <summary>Record the courses a floating thing holds in each of its columns — a cloud, which rests on
    /// nothing and so claims no column. Where two float over one column the record keeps the span holding
    /// both.</summary>
    public void ClaimAloft(IEnumerable<KeyValuePair<(int X, int Z), (int Floor, int TopCourse)>> spans)
    {
        foreach (var (cell, span) in spans)
            _aloft[cell] = _aloft.TryGetValue(cell, out var held)
                ? (Math.Min(held.Floor, span.Floor), Math.Max(held.TopCourse, span.TopCourse))
                : span;
    }

    /// <summary>Record the courses a floating thing holds, with the thing that holds them.</summary>
    public void ClaimAloftFor(StampId owner, ProvenancePass pass, IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> spans)
    {
        ClaimAloft(spans);
        _aloftOwned[owner] = (pass, spans);
    }

    /// <summary>Every column each of <paramref name="owners"/> ever claimed, in their order, leaving out an owner that claimed none.</summary>
    public IReadOnlyList<PlacementClaim> Placed(IEnumerable<StampId> owners)
    {
        var cells = new Dictionary<StampId, (ProvenancePass Pass, HashSet<(int X, int Z)> Cells)>();
        foreach (var (cell, stack) in _stack)
            foreach (var claim in stack)
                if (claim.Owner is { } owner)
                {
                    if (!cells.TryGetValue(owner, out var owned)) cells[owner] = owned = (claim.Pass, []);
                    owned.Cells.Add(cell);
                }
        var placed = new List<PlacementClaim>();
        foreach (var owner in owners.Distinct())
            if (_aloftOwned.TryGetValue(owner, out var aloft))
                placed.Add(new PlacementClaim(owner, aloft.Pass, [.. aloft.Spans.Keys], aloft.Spans));
            else if (cells.TryGetValue(owner, out var owned))
                placed.Add(new PlacementClaim(owner, owned.Pass, [.. owned.Cells]));
        return placed;
    }

    /// <summary>The newest claim of column <paramref name="x"/>, <paramref name="z"/> that owns course <paramref name="y"/>, or null.</summary>
    public ColumnClaim? ClaimAt(int x, int y, int z)
    {
        if (!_stack.TryGetValue((x, z), out var stack)) return null;
        for (var i = stack.Count - 1; i >= 0; i--)
            if (stack[i].Courses is { } courses && courses.Contains(y)) return stack[i];
        return null;
    }

    /// <summary>Every claim a column holds over every step, oldest first.</summary>
    public IReadOnlyList<ColumnClaim> StackAt(int x, int z) => _stack.TryGetValue((x, z), out var stack) ? stack : [];

    /// <summary>The courses floating things hold over a column, or null where nothing floats there. What stands
    /// in them is scenery: never stood on, and no part of the column a render reads from above.</summary>
    public (int Floor, int TopCourse)? AloftAt(int x, int z) => _aloft.TryGetValue((x, z), out var span) ? span : null;

    /// <summary>Every column something floats over, with the courses it holds.</summary>
    public IReadOnlyDictionary<(int X, int Z), (int Floor, int TopCourse)> Aloft => _aloft;

    public int Count => _claims.Count;

    /// <summary>Every claimed column with the last claim of it over every step, the step being recorded
    /// included, in no particular order.</summary>
    public IEnumerable<((int X, int Z) Cell, ProvenancePass Pass, StampId? Owner)> Claims =>
        _claims.Select(entry => (entry.Key, entry.Value.Pass, entry.Value.Owner));
}
