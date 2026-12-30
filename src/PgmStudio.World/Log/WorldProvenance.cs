using System.Runtime.InteropServices;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.World;

/// <summary>The build record of a world: its pieces, its steps in build order, and who owns each block after them.</summary>
public sealed class WorldProvenance
{
    private sealed class ColumnRecord
    {
        public readonly List<ColumnPiece> Held = [];
        public readonly List<int> LaidBy = [];
        public readonly List<(int Step, string? Part, CourseSet Courses)> Coloured = [];
        public readonly List<ColumnPiece> Paths = [];
        public readonly List<(PieceId Piece, string Part, CourseSet Courses)> KeptClear = [];

        public void KeepClear(PieceId piece, string part, CourseSet courses)
        {
            if (!KeptClear.Any(kept => kept.Piece == piece && courses.Except(kept.Courses).IsEmpty)) KeptClear.Add((piece, part, courses));
        }

        public ColumnRecord Copy()
        {
            var copy = new ColumnRecord();
            copy.Held.AddRange(Held);
            copy.LaidBy.AddRange(LaidBy);
            copy.Coloured.AddRange(Coloured);
            copy.Paths.AddRange(Paths);
            copy.KeptClear.AddRange(KeptClear);
            return copy;
        }

        public void Take(CourseSet courses)
        {
            for (var i = Held.Count - 1; i >= 0; i--)
            {
                var kept = Held[i].Courses.Except(courses);
                if (kept == Held[i].Courses) continue;
                if (!kept.IsEmpty) { Held[i] = Held[i] with { Courses = kept }; continue; }
                Held.RemoveAt(i);
                LaidBy.RemoveAt(i);
            }
            for (var i = Paths.Count - 1; i >= 0; i--)
            {
                Paths[i] = Paths[i] with { Courses = Paths[i].Courses.Except(courses) };
                if (Paths[i].Courses.IsEmpty) Paths.RemoveAt(i);
            }
            Uncolour(courses);
        }

        public void Uncolour(CourseSet courses)
        {
            for (var i = Coloured.Count - 1; i >= 0; i--)
            {
                var kept = Coloured[i].Courses.Except(courses);
                if (kept.IsEmpty) Coloured.RemoveAt(i);
                else Coloured[i] = Coloured[i] with { Courses = kept };
            }
        }
    }

    private readonly WorldProvenance? _before;
    private readonly Dictionary<Column, ColumnRecord> _columns = [];
    private readonly List<BuildStep> _steps = [];
    private readonly OrderedDictionary<PieceId, Piece> _pieces = [];
    private readonly List<(PieceId Piece, BlockPlace At)> _outside = [];

    /// <summary>An empty record, in the ground stage.</summary>
    public WorldProvenance() { }

    private WorldProvenance(WorldProvenance before)
    {
        _before = before;
        Stage = before.Stage;
        _steps.AddRange(before._steps);
        foreach (var piece in before.Pieces) List(piece);
    }

    /// <summary>The stage the build is in, a <see cref="BuildStages"/> word every step committed now takes.</summary>
    public string Stage { get; set; } = BuildStages.Ground;

    /// <summary>Every step of the build, in build order.</summary>
    public IReadOnlyList<BuildStep> Steps => _steps;

    /// <summary>Every piece placed so far, in the order they were laid.</summary>
    public IReadOnlyList<Piece> Pieces => _pieces.Values;

    /// <summary>Every piece the commit turned away for a block above or below the world, with the first such block.</summary>
    public IReadOnlyList<(PieceId Piece, BlockPlace At)> OutsideTheWorld => _outside;

    /// <summary>Notes that the commit turned <paramref name="piece"/> away for its block <paramref name="at"/>.</summary>
    internal void TurnAway(PieceId piece, BlockPlace at) => _outside.Add((piece, at));

    /// <summary>The pieces belonging to <paramref name="parent"/>, in the order they were laid.</summary>
    public IEnumerable<Piece> ChildrenOf(PieceId parent) => _pieces.Values.Where(piece => piece.Parent == parent);

    /// <summary>The pieces a step of which laid or coloured <paramref name="part"/>, in the order they were listed.</summary>
    public IReadOnlyList<Piece> PiecesLaying(string part)
    {
        var laying = Steps.Where(step => step.Laid.Concat(step.Coloured).Any(laid => StampParts.Within(laid.Name, part))).Select(step => step.Piece).ToHashSet();
        return [.. Pieces.Where(piece => laying.Contains(piece.Id))];
    }

    /// <summary>The piece called <paramref name="id"/> as it was listed, or null.</summary>
    public Piece? Listed(PieceId id) => _pieces.GetValueOrDefault(id);

    /// <summary>What <paramref name="piece"/> is called: the use of a house that has one, else its kind.</summary>
    public string WordOf(PieceId piece) => Listed(piece)?.Use ?? piece.Kind;

    /// <summary>Whether <paramref name="word"/> is the kind of <paramref name="piece"/> or the use of that house.</summary>
    public bool Is(PieceId piece, string? word) => piece.Kind == word || (word is not null && Listed(piece)?.Use == word);

    /// <summary>List <paramref name="piece"/>, keeping the first placement of a piece laid in several goes.</summary>
    public void List(Piece piece) => _pieces.TryAdd(piece.Id, piece);

    /// <summary>Appends <paramref name="step"/>: its piece owns what it laid, and nothing owns what it removed.</summary>
    public void AddStep(BuildStep step)
    {
        step = step with { Index = _steps.Count };
        _steps.Add(step);
        foreach (var (cell, removed) in step.Removed.SelectMany(part => part.Columns)) Changing(cell).Take(removed);
        foreach (var (part, columns) in step.Removed.Concat(step.Laid).Where(part => StampParts.KeepsClear(part.Name)))
            foreach (var (cell, courses) in columns) Changing(cell).KeepClear(step.Piece, part!, courses);
        foreach (var (part, columns) in ByName(step.Laid))
            foreach (var (cell, courses) in columns)
            {
                if (courses.IsEmpty) continue;
                var column = Changing(cell);
                column.Take(courses);
                column.Held.Add(new ColumnPiece(step.Piece, courses, part));
                column.LaidBy.Add(step.Index);
            }
        foreach (var (part, columns) in ByName(step.Coloured))
            foreach (var (cell, courses) in columns)
            {
                if (courses.IsEmpty) continue;
                var column = Changing(cell);
                column.Uncolour(courses);
                column.Coloured.Add((step.Index, part, courses));
                if (step.Piece.Kind == PieceKinds.Path) column.Paths.Add(new ColumnPiece(step.Piece, courses, part));
            }
    }

    private static IEnumerable<StepPart> ByName(IReadOnlyList<StepPart> parts)
    {
        if (parts.Count < 2 || Distinct(parts)) return parts;
        var named = new Dictionary<ValueTuple<string?>, Dictionary<Column, CourseSet>>();
        foreach (var part in parts)
        {
            var key = ValueTuple.Create(part.Name);
            if (!named.TryGetValue(key, out var held)) named[key] = held = [];
            foreach (var (cell, courses) in part.Columns)
            {
                ref var column = ref CollectionsMarshal.GetValueRefOrAddDefault(held, cell, out _);
                column = column.Union(courses);
            }
        }
        return named.Select(name => new StepPart(name.Key.Item1, name.Value));
    }

    private static bool Distinct(IReadOnlyList<StepPart> parts)
    {
        for (var at = 1; at < parts.Count; at++)
            for (var before = 0; before < at; before++)
                if (parts[at].Name == parts[before].Name) return false;
        return true;
    }

    /// <summary>The steps in which other pieces clear what <paramref name="step"/> laid inside them, its parent left out.</summary>
    /// <param name="step">The step committed last.</param>
    /// <param name="parent">The piece the step's piece belongs to, or null.</param>
    public IReadOnlyList<BuildStep> ClearedAfter(BuildStep step, PieceId? parent = null)
    {
        if (step.MayStandInside) return [];
        var cleared = new OrderedDictionary<(PieceId Piece, string Part), Dictionary<Column, CourseSet>>();
        foreach (var (cell, courses) in step.Laid.SelectMany(part => part.Columns))
            foreach (var kept in Reading(cell)?.KeptClear ?? [])
            {
                if (kept.Piece == step.Piece || kept.Piece == parent || kept.Courses.Intersect(courses) is not { IsEmpty: false } entered) continue;
                if (!cleared.TryGetValue((kept.Piece, kept.Part), out var columns)) cleared[(kept.Piece, kept.Part)] = columns = [];
                columns[cell] = columns.GetValueOrDefault(cell).Union(entered);
            }
        return [.. cleared.GroupBy(part => part.Key.Piece).Select(by => new BuildStep(step.Stage, BuildOperations.Change, by.Key)
            { Removed = [.. by.Select(part => new StepPart(part.Key.Part, part.Value))] })];
    }

    /// <summary>Whether block x, y, z is held in a cell a piece other than <paramref name="piece"/> and its <paramref name="parent"/> keeps clear.</summary>
    public bool HeldInside(PieceId piece, PieceId? parent, int x, int y, int z) =>
        Reading((x, z)) is { KeptClear.Count: > 0 } column
        && column.KeptClear.Any(kept => kept.Piece != piece && kept.Piece != parent && kept.Courses.Contains(y)) && BlockAt(x, y, z) is not null;

    /// <summary>What the record says of block x, y, z, or null for one nothing owns.</summary>
    public RecordedBlock? BlockAt(int x, int y, int z)
    {
        if (Reading((x, z)) is not { } column) return null;
        for (var i = column.Held.Count - 1; i >= 0; i--)
        {
            var held = column.Held[i];
            if (!held.Courses.Contains(y)) continue;
            var block = new RecordedBlock(held.Piece, held.Part, _steps[column.LaidBy[i]]);
            foreach (var (step, part, courses) in column.Coloured)
                if (courses.Contains(y)) return block with { Coloured = _steps[step], Colour = part };
            return block;
        }
        return null;
    }

    /// <summary>What each step still owns in a column, oldest step first.</summary>
    public IReadOnlyList<ColumnPiece> StackAt(int x, int z) => Reading((x, z))?.Held ?? [];

    /// <summary>What each step still owns in every column, oldest step first within a column.</summary>
    public IEnumerable<(Column Cell, ColumnPiece Held)> Every
    {
        get
        {
            foreach (var (cell, column) in Columns)
                foreach (var held in column.Held)
                    yield return (cell, held);
        }
    }

    /// <summary>The paths over a column with the blocks of each that nothing took since, oldest first; another piece owns them.</summary>
    public IReadOnlyList<ColumnPiece> PathsAt(int x, int z) => Reading((x, z))?.Paths ?? [];

    /// <summary>What <see cref="StackAt"/> answers, then the paths over the column.</summary>
    public IReadOnlyList<ColumnPiece> StackAndPathsAt(int x, int z) => PathsAt(x, z) is { Count: > 0 } paths ? [.. StackAt(x, z), .. paths] : StackAt(x, z);

    /// <summary>What <see cref="PathsAt"/> answers, for every column.</summary>
    public IEnumerable<(Column Cell, ColumnPiece Held)> EveryPath =>
        Columns.SelectMany(column => column.Value.Paths.Select(path => (column.Key, path)));

    /// <summary>Whatever owns the highest course of a column, among those <paramref name="among"/> takes where given, or null.</summary>
    public ColumnPiece? TopAt(int x, int z, Func<ColumnPiece, bool>? among = null)
    {
        ColumnPiece? top = null;
        foreach (var held in StackAt(x, z))
            if ((among?.Invoke(held) ?? true) && (top is not { } known || held.Courses.Highest > known.Courses.Highest)) top = held;
        return top;
    }

    /// <summary>Every block <paramref name="piece"/> owns, or a path coloured, or only those of <paramref name="part"/> where given, column by column.</summary>
    public IReadOnlyDictionary<Column, CourseSet> BlocksOf(PieceId piece, string? part = null)
    {
        var blocks = new Dictionary<Column, CourseSet>();
        var path = piece.Kind == PieceKinds.Path;
        foreach (var laid in _steps.Where(step => step.Piece == piece).SelectMany(step => path ? step.Coloured : step.Laid))
        {
            if (part is not null && !StampParts.Within(laid.Name, part)) continue;
            foreach (var cell in laid.Columns.Keys)
            {
                if (blocks.ContainsKey(cell)) continue;
                var owned = default(CourseSet);
                foreach (var held in path ? PathsAt(cell.X, cell.Z) : StackAt(cell.X, cell.Z))
                    if (held.Piece == piece && (part is null || StampParts.Within(held.Part, part))) owned = owned.Union(held.Courses);
                if (!owned.IsEmpty) blocks[cell] = owned;
            }
        }
        return blocks;
    }

    /// <summary>The room a pad or a house belongs to, or the piece itself.</summary>
    public PieceId WholePieceOf(PieceId piece) =>
        (piece.Kind == PieceKinds.House || Array.IndexOf(PieceKinds.Pads, piece.Kind) >= 0) && Listed(piece)?.Parent is { } house ? house : piece;

    /// <summary>Every block <paramref name="piece"/> owns, with those of its pad and of what stands for it, column by column.</summary>
    public IReadOnlyDictionary<Column, CourseSet> WholeOf(PieceId piece)
    {
        var whole = BlocksOf(piece);
        foreach (var child in piece.Kind != PieceKinds.House ? [] : ChildrenOf(piece).Where(child => WholePieceOf(child.Id) == piece))
            whole = BlocksOf(child.Id).Concat(whole).GroupBy(column => column.Key, column => column.Value)
                .ToDictionary(column => column.Key, column => column.Aggregate((all, courses) => all.Union(courses)));
        return whole;
    }

    /// <summary>Whether <paramref name="house"/> is a pad on open ground, with no block round it.</summary>
    public bool IsOpenRoom(PieceId house) =>
        house.Kind == PieceKinds.House && BlocksOf(house).Count == 0 && WholeOf(house).Count > 0
        && ChildrenOf(house).All(child => child.Id.Kind != PieceKinds.House || BlocksOf(child.Id).Count == 0);

    /// <summary>The smallest box holding every block of <paramref name="piece"/> as a whole, or null where it owns none.</summary>
    public BlockCuboid? BoxOf(PieceId piece) => Around(WholeOf(piece));

    /// <summary>The smallest box holding every block <paramref name="piece"/> laid as one of <paramref name="parts"/>, or null.</summary>
    public BlockCuboid? LaidBox(PieceId piece, params string[] parts) =>
        Around([.. _steps.Where(step => step.Piece == piece).SelectMany(step => step.Laid)
            .Where(laid => parts.Any(part => StampParts.Within(laid.Name, part))).SelectMany(laid => laid.Columns)]);

    /// <summary>The box of everything <paramref name="piece"/> laid except its part <paramref name="part"/>.</summary>
    public BlockCuboid? LaidBoxBut(PieceId piece, string part) =>
        Around([.. _steps.Where(step => step.Piece == piece).SelectMany(step => step.Laid)
            .Where(laid => !StampParts.Within(laid.Name, part)).SelectMany(laid => laid.Columns)]);

    /// <summary>Every place <paramref name="piece"/> laid or cleared as one of <paramref name="parts"/>, column by column.</summary>
    public IReadOnlyDictionary<Column, CourseSet> PlacesOf(PieceId piece, params string[] parts) =>
        _steps.Where(step => step.Piece == piece).SelectMany(step => step.Laid.Concat(step.Removed))
            .Where(written => parts.Any(part => StampParts.Within(written.Name, part))).SelectMany(written => written.Columns)
            .GroupBy(column => column.Key, column => column.Value)
            .ToDictionary(column => column.Key, column => column.Aggregate((all, courses) => all.Union(courses)));

    /// <summary>The cells <paramref name="piece"/> keeps clear of other pieces, column by column.</summary>
    public IReadOnlyDictionary<Column, CourseSet> KeptClearBy(PieceId piece) =>
        _steps.Where(step => step.Piece == piece).SelectMany(step => step.Removed.Concat(step.Laid)).Where(part => StampParts.KeepsClear(part.Name)).SelectMany(part => part.Columns)
            .GroupBy(column => column.Key, column => column.Value)
            .ToDictionary(column => column.Key, column => column.Aggregate((all, courses) => all.Union(courses)));

    private static BlockCuboid? Around(IReadOnlyCollection<KeyValuePair<Column, CourseSet>> blocks) =>
        blocks.Count == 0 ? null
        : BlockCuboid.FromLast(blocks.Min(column => column.Key.X), blocks.Min(column => column.Value.Lowest), blocks.Min(column => column.Key.Z),
            blocks.Max(column => column.Key.X), blocks.Max(column => column.Value.Highest), blocks.Max(column => column.Key.Z));

    /// <summary>Every column each of <paramref name="pieces"/> owns or paved a block in, in their order, without those owning none.</summary>
    public IReadOnlyList<(PieceId Piece, IReadOnlyList<Column> Cells)> ColumnsOf(IEnumerable<PieceId> pieces)
    {
        var asked = pieces.Distinct().ToDictionary(piece => piece, _ => new HashSet<Column>());
        foreach (var (cell, held) in Every.Concat(EveryPath))
            if (asked.TryGetValue(held.Piece, out var cells)) cells.Add(cell);
        return [.. asked.Where(piece => piece.Value.Count > 0)
                        .Select(piece => (piece.Key, (IReadOnlyList<Column>)[.. piece.Value]))];
    }

    /// <summary>The last ground step at a column that ran for a piece other than the undivided ground, or null.</summary>
    public Func<Column, BuildStep?> ShapedBy()
    {
        var shaping = _steps.Where(step => step.Stage == BuildStages.Ground && step.Piece.Kind != PieceKinds.Ground)
            .Select(step => (Step: step, Columns: step.Columns.ToHashSet())).Reverse().ToList();
        return cell => shaping.FirstOrDefault(shaped => shaped.Columns.Contains(cell)).Step;
    }

    /// <summary>The record as it stood once <paramref name="step"/> was committed.</summary>
    public WorldProvenance After(BuildStep step) => Of(_steps.Take(step.Index + 1), step.Stage);

    /// <summary>Appends a step of <paramref name="of"/> to this record and lists its piece.</summary>
    public void Append(BuildStep step, WorldProvenance of)
    {
        AddStep(step);
        if (of.Listed(step.Piece) is { } piece) List(piece);
    }

    /// <summary>The record of the steps <paramref name="keeps"/> alone, in the order they were committed.</summary>
    public WorldProvenance Only(Func<BuildStep, bool> keeps) => Of(_steps.Where(keeps), Stage);

    private WorldProvenance Of(IEnumerable<BuildStep> steps, string stage)
    {
        var record = new WorldProvenance { Stage = stage };
        foreach (var past in steps) record.AddStep(past);
        var begun = record._steps.Select(past => past.Piece).ToHashSet();
        foreach (var piece in Pieces)
            if (begun.Contains(piece.Id)) record.List(piece);
        return record;
    }

    /// <summary>This record with <paramref name="candidates"/> listed and committed over it, good until the next commit here.</summary>
    /// <param name="candidates">Each piece with the step that lays it.</param>
    /// <param name="after">The steps that follow them, or none.</param>
    public WorldProvenance With(IEnumerable<(Piece Piece, BuildStep Step)> candidates, IEnumerable<BuildStep>? after = null)
    {
        var record = new WorldProvenance(this);
        foreach (var (piece, step) in candidates)
        {
            record.List(piece);
            record.AddStep(step);
        }
        foreach (var step in after ?? []) record.AddStep(step);
        return record;
    }

    /// <summary>The record without its candidates, or this one where it holds none.</summary>
    public WorldProvenance Before => _before ?? this;

    /// <summary>The record of the blocks of <paramref name="kept"/> alone, each still owned as here, with nothing removed.</summary>
    public WorldProvenance Keeping(IReadOnlyDictionary<Column, CourseSet> kept)
    {
        var owned = kept.ToDictionary(column => column.Key, column => StackAt(column.Key.X, column.Key.Z)
            .Aggregate(default(CourseSet), (all, held) => all.Union(held.Courses)).Intersect(column.Value));
        IReadOnlyList<StepPart> Within(IReadOnlyList<StepPart> parts) =>
        [
            .. parts.Select(part => part with
                {
                    Columns = part.Columns.Select(column => (column.Key, Courses: column.Value.Intersect(owned.GetValueOrDefault(column.Key))))
                        .Where(column => !column.Courses.IsEmpty).ToDictionary(column => column.Key, column => column.Courses),
                })
                .Where(part => part.Columns.Count > 0),
        ];
        var record = new WorldProvenance { Stage = Stage };
        foreach (var step in _steps)
            if ((Within(step.Laid), Within(step.Coloured)) is var (laid, coloured) && laid.Count + coloured.Count > 0)
                record.AddStep(new BuildStep(step.Stage, step.Operation, step.Piece) { Laid = laid, Coloured = coloured });
        foreach (var piece in Pieces) record.List(piece);
        return record;
    }

    private ColumnRecord? Reading(Column cell) =>
        _columns.TryGetValue(cell, out var column) ? column : _before?.Reading(cell);

    private ColumnRecord Changing(Column cell)
    {
        if (!_columns.TryGetValue(cell, out var column)) _columns[cell] = column = _before?.Reading(cell)?.Copy() ?? new ColumnRecord();
        return column;
    }

    private IEnumerable<KeyValuePair<Column, ColumnRecord>> Columns =>
        _before is null ? _columns : _columns.Concat(_before.Columns.Where(column => !_columns.ContainsKey(column.Key)));
}
