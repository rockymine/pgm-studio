using PgmStudio.Build.Masks;
using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>What a question reads off a record.</summary>
/// <param name="Record">The build record.</param>
/// <param name="Fold">The symmetry, for patterns at the drawn copy.</param>
/// <param name="Halls">Every hall of the map.</param>
/// <param name="Stacked">The stack water, or null.</param>
/// <param name="Regions">The columns of each place word, or null.</param>
public sealed record RecordSource(WorldProvenance Record, Fold Fold, IReadOnlyList<Enclosure> Halls, StackedWater? Stacked,
    IReadOnlyDictionary<string, Columns>? Regions = null);

/// <summary>A record question answered at its moments.</summary>
/// <param name="Steps">The steps cut to the blocks every mask holds for.</param>
/// <param name="Names">Block counts by name for each step index.</param>
/// <param name="End">The world after the last step asked.</param>
/// <param name="Ended">The record after the last step asked.</param>
public sealed record RecordAnswer(IReadOnlyList<BuildStep> Steps, IReadOnlyDictionary<int, IReadOnlyList<(string Block, int Blocks)>> Names,
    VoxelWorld End, WorldProvenance Ended);

/// <summary>Walks a record, asking masks of blocks at their moment.</summary>
public static class RecordMoments
{
    /// <summary>Cuts the steps to the blocks that pass: laid and painted after their step, removed before it.</summary>
    /// <param name="source">What is walked.</param>
    /// <param name="cut">The steps already narrowed by the other words.</param>
    /// <param name="masks">Every one has to hold, none for all blocks.</param>
    /// <param name="through">The last step's number, or null for the end.</param>
    public static RecordAnswer Of(RecordSource source, IReadOnlyList<BuildStep> cut, IReadOnlyList<Mask> masks, int? through = null)
    {
        var wanted = cut.ToDictionary(step => step.Index);
        var (world, log) = (new VoxelWorld(), new WorldProvenance());
        var answer = new List<BuildStep>();
        var names = new Dictionary<int, IReadOnlyList<(string, int)>>();
        foreach (var step in source.Record.Steps.Take(through ?? source.Record.Steps.Count))
        {
            var asked = wanted.GetValueOrDefault(step.Index);
            var tally = new Dictionary<string, int>(StringComparer.Ordinal);
            var removed = asked is null ? [] : new Moment(source, world, log, masks).Cut(asked.Removed, tally, removing: true);
            world = world.After(step);
            log.Append(step, source.Record);
            if (asked is null) continue;
            var after = new Moment(source, world, log, masks);
            var kept = asked with { Removed = removed, Laid = after.Cut(asked.Laid, tally), Coloured = after.Cut(asked.Coloured, tally) };
            if (masks.Count > 0 && kept.Laid.Count + kept.Coloured.Count + kept.Removed.Count == 0) continue;
            answer.Add(kept);
            names[step.Index] = Ranked(tally);
        }
        return new RecordAnswer(answer, names, world, log);
    }

    /// <summary>Whether every mask holds for a block of the finished <paramref name="world"/>.</summary>
    /// <param name="source">The record and what the masks look at.</param>
    /// <param name="world">The world as built.</param>
    /// <param name="masks">The masks asked.</param>
    public static Func<int, int, int, bool> Holding(RecordSource source, VoxelWorld world, IReadOnlyList<Mask> masks)
    {
        var moment = new Moment(source, world, source.Record, masks);
        return (x, y, z) => moment.Passes(new Column(x, z), y);
    }

    /// <summary>The blocks of the steps asked that stand after the last of them, each counted once.</summary>
    /// <param name="source">What is walked.</param>
    /// <param name="keeps">Which steps are asked about, or null for all.</param>
    /// <param name="masks">Every one has to hold, none for all blocks.</param>
    /// <param name="box">Keeps the blocks inside it, or null.</param>
    /// <param name="after">Steps skipped from the first one.</param>
    /// <param name="through">The moment asked, a step number, or null.</param>
    public static RecordAnswer Standing(RecordSource source, Func<BuildStep, bool>? keeps, IReadOnlyList<Mask> masks,
        BlockCuboid? box = null, int after = 0, int? through = null)
    {
        var log = new WorldProvenance();
        var steps = source.Record.Steps.Take(through ?? source.Record.Steps.Count).ToList();
        foreach (var step in steps) log.Append(step, source.Record);
        var world = new VoxelWorld().With(steps.SelectMany(RecordPlayback.Written));
        var moment = new Moment(source, world, log, masks);
        var answer = new List<BuildStep>();
        var names = new Dictionary<int, IReadOnlyList<(string, int)>>();
        bool Asked(BuildStep step) => step.Index >= after && keeps?.Invoke(step) != false;
        foreach (var step in steps.Where(Asked))
        {
            var tally = new Dictionary<string, int>(StringComparer.Ordinal);
            var laid = moment.Cut(Held(step.Laid, (cell, y, block) => block.Laid.Index == step.Index), tally);
            var painted = moment.Cut(Held(step.Coloured, (cell, y, block) => block.Coloured?.Index == step.Index && !Asked(block.Laid)), tally);
            if (laid.Count + painted.Count == 0) continue;
            answer.Add(step with { Laid = laid, Coloured = painted, Removed = [] });
            names[step.Index] = Ranked(tally);
        }
        return new RecordAnswer(answer, names, world, log);

        IReadOnlyList<StepPart> Held(IReadOnlyList<StepPart> parts, Func<Column, int, RecordedBlock, bool> holds) =>
        [
            .. ByStanding(parts.Select(part => part with
            {
                Columns = part.Columns.Where(column => box is not { } volume || volume.Footprint.Contains(column.Key))
                    .Select(column => (column.Key, Courses: column.Value.Courses()
                        .Where(y => (box is not { } volume || y >= volume.MinY && y <= volume.LastY) && log.BlockAt(column.Key.X, y, column.Key.Z) is { } block && holds(column.Key, y, block))
                        .Aggregate(default(CourseSet), (all, y) => all.With(y))))
                    .Where(column => !column.Courses.IsEmpty).ToDictionary(column => column.Key, column => column.Courses),
            }).Where(part => part.Columns.Count > 0)),
        ];

        IEnumerable<StepPart> ByStanding(IEnumerable<StepPart> parts) => parts.SelectMany(part => part.Columns
            .SelectMany(column => column.Value.Courses().Select(y => (column.Key, Y: y, Read: BlockRead.Of(world, column.Key.X, y, column.Key.Z))))
            .GroupBy(place => (place.Read.Id, place.Read.Data))
            .Select(block => part with
            {
                Block = block.Key,
                Columns = block.GroupBy(place => place.Key)
                    .ToDictionary(column => column.Key, column => column.Aggregate(default(CourseSet), (all, place) => all.With(place.Y))),
            }));
    }

    private static IReadOnlyList<(string, int)> Ranked(Dictionary<string, int> tally) =>
        [.. tally.OrderByDescending(one => one.Value).ThenBy(one => one.Key, StringComparer.Ordinal).Select(one => (one.Key, one.Value))];

    private sealed class Moment
    {
        private readonly VoxelWorld world;
        private readonly WorldProvenance log;
        private readonly RecordSource source;
        private readonly MaskSurroundings around;
        private readonly IReadOnlyList<Mask> masks;
        private readonly Dictionary<Column, int?> tops = [];
        private readonly Dictionary<Column, int?> slopes = [];

        public Moment(RecordSource source, VoxelWorld world, WorldProvenance log, IReadOnlyList<Mask> stated)
        {
            (this.source, this.world, this.log) = (source, world, log);
            around = new MaskSurroundings(world, source.Fold.Canonical, null, log,
                (id, parts) => PiecePlaces.Of(log, source.Halls, source.Stacked, id, parts),
                (named, parts, seen, lowest) => PiecePlaces.Stands(log, world, source.Regions, source.Halls, source.Stacked, named, parts, seen, lowest));
            masks = [.. stated.Select(mask => mask.Read(around))];
        }

        public IReadOnlyList<StepPart> Cut(IReadOnlyList<StepPart> parts, Dictionary<string, int> tally, bool removing = false)
        {
            var kept = new List<StepPart>(parts.Count);
            foreach (var part in parts)
            {
                var columns = new Dictionary<Column, CourseSet>();
                foreach (var (cell, courses) in part.Columns)
                {
                    var passing = courses.Courses().Where(y => Passes(cell, y)).Aggregate(default(CourseSet), (all, y) => all.With(y));
                    if (passing.IsEmpty) continue;
                    columns[cell] = passing;
                    foreach (var y in passing.Courses())
                    {
                        var read = BlockRead.Of(world, cell.X, y, cell.Z);
                        var (id, data) = removing || part.Block is not { } set ? (read.Id, read.Data) : set;
                        var name = Blocks.Name(id, data);
                        tally[name] = tally.GetValueOrDefault(name) + 1;
                    }
                }
                if (columns.Count > 0) kept.Add(part with { Columns = columns });
            }
            return kept;
        }

        public bool Passes(Column cell, int y)
        {
            if (masks.Count == 0) return true;
            var top = TopAt(cell);
            var position = new MaskPosition(cell, source.Fold.Canonical(cell.X, cell.Z), top ?? y - 1, Slope: SlopeAt(cell), Around: around).At(y);
            return Mask.AllHold(masks, in position);
        }

        private int? TopAt(Column cell)
        {
            if (tops.TryGetValue(cell, out var known)) return known;
            return tops[cell] = RuledGround.TopOf(world, log, cell, RuledGround.GroundAt(log, cell));
        }

        private int? SlopeAt(Column cell)
        {
            if (slopes.TryGetValue(cell, out var known)) return known;
            return slopes[cell] = TopAt(cell) is not { } top ? null : TerrainProfile.LedgeSlope((dx, dz) =>
            {
                var beside = cell.Shifted(dx, dz);
                return TopAt(beside) is { } other && !BlockRead.Of(world, beside.X, other + 1, beside.Z).Is(BlockTag.Full) ? other : top;
            });
        }
    }
}
