using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>The build record of a built world: its steps in build order, and per column the claims, each block owned by its last writer.</summary>
public sealed class WorldProvenance
{
    private Dictionary<(int X, int Z), List<ColumnClaim>> _open = [];
    private readonly Dictionary<(int X, int Z), List<ColumnClaim>> _stack = [];
    private readonly List<BuildStep> _steps = [];
    private List<ThingPlacement> _placing = [];

    /// <summary>Record what one step of the build wrote, and close it: the columns claimed since the step before it
    /// was added are the step's claims (<see cref="BuildStep.Claims"/>), over any it already carries. Steps are kept
    /// in the order they are added, which is the order the build ran them.</summary>
    public void AddStep(BuildStep step)
    {
        foreach (var (cell, stack) in step.Stacks)
            foreach (var claim in stack) Index(cell, claim);
        if (_open.Count > 0)
        {
            var stacks = new Dictionary<(int X, int Z), IReadOnlyList<ColumnClaim>>(step.Stacks);
            foreach (var (cell, open) in _open)
                if (open.Count > 0) stacks[cell] = stacks.TryGetValue(cell, out var carried) ? [.. carried, .. open] : open;
            step = step with { Stacks = stacks };
            _open = [];
        }
        if (_placing.Count > 0)
        {
            step = step with { Placements = [.. step.Placements, .. _placing] };
            _placing = [];
        }
        Clear(step.Removed);
        foreach (var cell in step.Stacks.Keys) Yield(cell);
        _steps.Add(step);
    }

    /// <summary>The step that last set block x, y, z; null where a later step removed it or pastPaint leaves paint.</summary>
    public BuildStep? LaidAt(int x, int y, int z, bool pastPaint = false)
    {
        for (var index = _steps.Count - 1; index >= 0; index--)
        {
            var step = _steps[index];
            if (step.Removed.TryGetValue((x, z), out var removed) && removed.Contains(y)) return null;
            if (pastPaint && step.Kind == BuildStepKinds.Paint) continue;
            if (step.Courses.TryGetValue((x, z), out var set) && set.Contains(y)) return step;
        }
        return null;
    }

    /// <summary>Record for the open step where a thing was put from a recipe.</summary>
    public void Place(ThingPlacement placement) => _placing.Add(placement);

    /// <summary>Every thing placed from a recipe, in build order.</summary>
    public IEnumerable<ThingPlacement> Placements => _steps.SelectMany(step => step.Placements);

    /// <summary>Every column a claim of one thing holds, every image of it, by its owner's family and unit.</summary>
    public IEnumerable<(int X, int Z)> ColumnsOf((string Kind, string Unit) thing) =>
        _stack.Where(entry => entry.Value.Any(claim => claim.Owner?.Identity == thing)).Select(entry => entry.Key);

    /// <summary>Every stage the build recorded, in build order — what a later stage, a check or a render reads
    /// to know which stage laid which courses of a column, where the column claims answer only who claimed it
    /// last.</summary>
    public IReadOnlyList<BuildStep> Steps => _steps;

    /// <summary>Claim for the open step the courses a thing laid in each column, dropping a column it laid nothing in.</summary>
    public void Claim(IEnumerable<(int X, int Z)> cells, IReadOnlyDictionary<(int X, int Z), CourseSet> courses,
                      StampId owner, string? part = null)
    {
        foreach (var cell in cells)
            if (courses.TryGetValue(cell, out var owned) && !owned.IsEmpty) Set(cell, new ColumnClaim(owner, owned, part));
    }

    private void Clear(IReadOnlyDictionary<(int X, int Z), CourseSet> removed)
    {
        foreach (var (cell, courses) in removed)
        {
            if (courses.IsEmpty || !_stack.TryGetValue(cell, out var stack)) continue;
            var open = _open.GetValueOrDefault(cell) ?? [];
            var kept = Kept(stack.Take(stack.Count - open.Count), courses).ToList();
            var keptOpen = Kept(open, courses).ToList();
            stack.Clear();
            stack.AddRange(kept);
            stack.AddRange(keptOpen);
            if (stack.Count == 0) _stack.Remove(cell);
            if (_open.ContainsKey(cell)) _open[cell] = keptOpen;
        }


        static IEnumerable<ColumnClaim> Kept(IEnumerable<ColumnClaim> claims, CourseSet courses) =>
            claims.Select(claim => claim with { Courses = claim.Courses?.Except(courses) })
                  .Where(claim => claim.Courses is { IsEmpty: false });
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

    /// <summary>Every block <paramref name="owner"/> owns, column by column, leaving out courses a newer claim of the column took.</summary>
    public IReadOnlyDictionary<(int X, int Z), CourseSet> BlocksOf(StampId owner)
    {
        var blocks = new Dictionary<(int X, int Z), CourseSet>();
        foreach (var (cell, stack) in _stack)
        {
            var (taken, owned) = (default(CourseSet), default(CourseSet));
            for (var i = stack.Count - 1; i >= 0; i--)
            {
                if (stack[i].Courses is not { } courses) continue;
                if (stack[i].Owner == owner) owned = owned.Union(courses.Except(taken));
                taken = taken.Union(courses);
            }
            if (!owned.IsEmpty) blocks[cell] = owned;
        }
        return blocks;
    }

    /// <summary>The smallest box holding every course <paramref name="owner"/> claims, or null where it claims none.</summary>
    public BlockCuboid? BoxOf(StampId owner)
    {
        BlockCuboid? box = null;
        foreach (var (cell, stack) in _stack)
            foreach (var claim in stack)
                if (claim.Owner == owner && claim.Courses is { IsEmpty: false } owned)
                    box = box is not { } held
                        ? BlockCuboid.FromLast(cell.X, owned.Lowest, cell.Z, cell.X, owned.Highest, cell.Z)
                        : BlockCuboid.FromLast(Math.Min(held.MinX, cell.X), Math.Min(held.MinY, owned.Lowest), Math.Min(held.MinZ, cell.Z),
                                               Math.Max(held.LastX, cell.X), Math.Max(held.LastY, owned.Highest), Math.Max(held.LastZ, cell.Z));
        return box;
    }

    private void Set((int X, int Z) cell, ColumnClaim claim)
    {
        Index(cell, claim);
        if (!_open.TryGetValue(cell, out var open)) _open[cell] = open = [];
        open.Add(claim);
    }

    private void Yield((int X, int Z) cell)
    {
        if (!_stack.TryGetValue(cell, out var stack)) return;
        var taken = default(CourseSet);
        for (var i = stack.Count - 1; i >= 0; i--)
        {
            if (stack[i].Courses is not { } courses) continue;
            var kept = courses.Except(taken);
            taken = taken.Union(courses);
            if (kept.IsEmpty) stack.RemoveAt(i);
            else if (kept != courses) stack[i] = stack[i] with { Courses = kept };
        }
        if (stack.Count == 0) _stack.Remove(cell);
    }

    private void Index((int X, int Z) cell, ColumnClaim claim)
    {
        if (!_stack.TryGetValue(cell, out var stack)) _stack[cell] = stack = [];
        stack.Add(claim);
    }

    /// <summary>Every column each of <paramref name="owners"/> ever claimed, in their order, leaving out an owner that claimed none.</summary>
    public IReadOnlyList<PlacementClaim> Placed(IEnumerable<StampId> owners)
    {
        var cells = new Dictionary<StampId, HashSet<(int X, int Z)>>();
        foreach (var (cell, stack) in _stack)
            foreach (var claim in stack)
                if (claim.Owner is { } owner)
                {
                    if (!cells.TryGetValue(owner, out var owned)) cells[owner] = owned = [];
                    owned.Add(cell);
                }
        var placed = new List<PlacementClaim>();
        foreach (var owner in owners.Distinct())
            if (cells.TryGetValue(owner, out var owned))
                placed.Add(new PlacementClaim(owner, [.. owned]));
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

    /// <summary>Every claim of every column, oldest first within a column, in no particular column order.</summary>
    public IEnumerable<((int X, int Z) Cell, ColumnClaim Claim)> Every =>
        _stack.SelectMany(entry => entry.Value.Select(claim => (entry.Key, claim)));

    /// <summary>The claim owning the highest course of a column, among those <paramref name="among"/> takes where given, or null.</summary>
    public ColumnClaim? TopAt(int x, int z, Func<ColumnClaim, bool>? among = null)
    {
        if (!_stack.TryGetValue((x, z), out var stack)) return null;
        ColumnClaim? top = null;
        for (var i = stack.Count - 1; i >= 0; i--)
            if ((among?.Invoke(stack[i]) ?? true) && stack[i].Courses is { IsEmpty: false } courses && (top?.Courses is not { } held || courses.Highest > held.Highest))
                top = stack[i];
        return top;
    }
}
