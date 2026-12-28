using PgmStudio.Build.Reading;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>The axis an upright cut runs along, the other one held fixed.</summary>
public enum SectionAxis { AlongX, AlongZ }

/// <summary>A vertical cut through a built world as characters: each block by what it is, else by where it stands or who owns it.</summary>
public static class SectionText
{
    public const char Air = '.';
    public const char Void = ' ';
    public const char Liquid = '~';
    public const char Log = 'I';
    public const char LeafOrPlant = 'T';
    public const char Bedrock = 'X';
    public const char Ground = '#';
    public const char Storey = 'L';
    public const char House = 'H';
    public const char Object = 'M';
    public const char Spawn = 'S';
    public const char GoalMarker = '!';
    public const char Wool = 'W';
    public const char Piece = 'o';

    /// <summary>How many blocks behind the cut a projection looks at most.</summary>
    public const int MaxDepth = 16;

    private static readonly (char Glyph, string Name)[] Legend =
    [
        (Air, "air"), (Void, "void"), (Liquid, "liquid"), (Log, "log"), (LeafOrPlant, "leaf/plant"),
        (Bedrock, "bedrock"), (Ground, "ground"), (Storey, "storey"), (House, "house"), (Object, "object"),
        (Spawn, "spawn"), (GoalMarker, "monument/core/sky marker"), (Wool, "wool"), (Piece, "piece"),
    ];

    /// <summary>The cut as characters, one every <paramref name="every"/> blocks across; <paramref name="groundLayer"/> is the layer read as terrain.</summary>
    public static string? Render(VoxelWorld world, WorldProvenance provenance,
        IReadOnlyDictionary<Column, int> surface, IReadOnlyList<ColumnSegment>? columns,
        string groundLayer, SectionAxis axis, int from, int to, int at, int? yMin, int? yMax, int depth,
        int every)
    {
        if (from > to) (from, to) = (to, from);
        if (every < 1) every = 1;

        var (gathered, loadedChunks) = Gather(
            world, axis, from, to, at, Math.Clamp(depth, 0, MaxDepth));
        if (gathered.Count == 0) return null;

        var lowestFound = gathered.Values.SelectMany(stack => stack.Keys).Min();
        var highestFound = gathered.Values.SelectMany(stack => stack.Keys).Max();
        var lowest = yMin ?? Math.Max(0, lowestFound - 1);
        var highest = yMax ?? Math.Min(255, highestFound + 1);
        if (highest < lowest) (lowest, highest) = (highest, lowest);

        var topOnGround = HeightDifference.TopOnGround(provenance, PieceKinds.Flora);
        var byCell = (columns ?? []).GroupBy(segment => segment.Cell)
            .ToDictionary(group => group.Key, group => group.ToList());

        char Classify(int cut, int y)
        {
            if (!gathered.TryGetValue(cut, out var stack) || !stack.TryGetValue(y, out var block))
                return loadedChunks.Contains(ChunkOf(axis, cut, at)) ? Air : Void;

            if (Blocks.Is(block.Id, BlockTag.Liquid)) return Liquid;
            if (Blocks.Is(block.Id, BlockTag.Log)) return Log;
            if (Blocks.Is(block.Id, BlockTag.Leaves | BlockTag.Growing)) return LeafOrPlant;
            if (block.Id == Blocks.Bedrock) return Bedrock;

            Column cell = axis == SectionAxis.AlongX ? (cut, at + block.Behind) : (at + block.Behind, cut);
            if (surface.TryGetValue(cell, out var top) && y < top
                && (provenance.BlockAt(cell.X, y, cell.Z)?.Piece is not { } laid || Array.IndexOf(PieceKinds.Paved, laid.Kind) >= 0)) return Ground;

            if (byCell.TryGetValue(cell, out var segments))
                foreach (var segment in segments)
                    if (segment.Layer != groundLayer && y >= segment.YFloor && y < segment.YTop) return Storey;

            if ((provenance.BlockAt(cell.X, y, cell.Z)?.Piece ?? topOnGround(cell.X, cell.Z)?.Piece) is not { } owner) return Piece;
            var whole = provenance.WholePieceOf(owner);
            return provenance.WordOf(whole) switch
            {
                PieceKinds.Spawn => Spawn,
                PieceKinds.Destroyable or PieceKinds.Core or PieceKinds.Marker => GoalMarker,
                PieceKinds.WoolRoom => Wool,
                PieceKinds.Object => Object,
                _ => whole.Built ? House : Piece,
            };
        }

        var along = axis == SectionAxis.AlongX ? "x" : "z";
        var fixedLabel = axis == SectionAxis.AlongX ? "z" : "x";
        var used = new HashSet<char>();
        var rows = new System.Text.StringBuilder();
        for (var y = highest; y >= lowest; y--)
        {
            rows.Append(y % 4 == 0 ? $"y{y,3} " : "     ");
            for (var cut = from; cut <= to; cut += every)
            {
                var glyph = Classify(cut, y);
                used.Add(glyph);
                rows.Append(glyph);
            }
            rows.Append('\n');
        }

        var written = new System.Text.StringBuilder();
        written.AppendLine($"SECTION  cut at {fixedLabel}={at} (along {along}), {along} {from}..{to} across "
            + $"({every} block per char), y{highest} at the top row down to y{lowest}");

        written.Append("KEY  ");
        foreach (var (glyph, name) in Legend)
            if (used.Contains(glyph)) written.Append(glyph).Append(' ').Append(name).Append("   ");
        written.AppendLine();

        written.Append(rows);

        TextGrid.Ruler(written, "     ", from, (to - from) / every + 1, every);

        written.Append("grnd ");
        for (var cut = from; cut <= to; cut += every)
        {
            Column cell = axis == SectionAxis.AlongX ? (cut, at) : (at, cut);
            written.Append(surface.TryGetValue(cell, out var top) ? TextGrid.Base36(top - lowest) : ' ');
        }
        written.AppendLine();
        return written.ToString();
    }

    private readonly record struct Gathered(
        Dictionary<int, Dictionary<int, (int Id, int Data, int Behind)>> Columns,
        HashSet<(int Cx, int Cz)> LoadedChunks);

    private static Gathered Gather(VoxelWorld world, SectionAxis axis, int rangeMin, int rangeMax, int fixedCoord, int depth)
    {
        var columns = new Dictionary<int, Dictionary<int, (int Id, int Data, int Behind)>>();
        for (var behind = 0; behind <= depth; behind++)
        {
            var at = fixedCoord + behind;
            var plane = axis == SectionAxis.AlongX
                ? BlockCuboid.FromLast(rangeMin, 0, at, rangeMax, VoxelWorld.MaxHeight - 1, at)
                : BlockCuboid.FromLast(at, 0, rangeMin, at, VoxelWorld.MaxHeight - 1, rangeMax);
            foreach (var (x, z, runs) in WorldColumns.Of(world, plane))
            {
                var cut = axis == SectionAxis.AlongX ? x : z;
                if (!columns.TryGetValue(cut, out var stack)) columns[cut] = stack = [];
                foreach (var run in runs)
                    for (var y = run.YBottom; y <= run.YTopCourse; y++) stack.TryAdd(y, (run.BlockId, run.BlockData, behind));
            }
        }
        return new Gathered(columns, [.. world.ChunkCoords]);
    }

    /// <summary>The blocks the chunks of the world span across a cut along <paramref name="axis"/>, or null without a chunk.</summary>
    public static (int Min, int Max)? Span(VoxelWorld world, SectionAxis axis)
    {
        int? min = null, max = null;
        foreach (var (chunkX, chunkZ) in world.Chunks.Keys)
        {
            var index = axis == SectionAxis.AlongX ? chunkZ : chunkX;
            min = min is { } low ? Math.Min(low, index) : index;
            max = max is { } high ? Math.Max(high, index) : index;
        }
        return min is { } lowChunk && max is { } highChunk ? (lowChunk * 16, highChunk * 16 + 15) : null;
    }

    private static (int Cx, int Cz) ChunkOf(SectionAxis axis, int cut, int fixedCoord) =>
        axis == SectionAxis.AlongX ? (FloorDiv16(cut), FloorDiv16(fixedCoord)) : (FloorDiv16(fixedCoord), FloorDiv16(cut));

    private static int FloorDiv16(int value) => value >= 0 ? value / 16 : (value - 15) / 16;
}
