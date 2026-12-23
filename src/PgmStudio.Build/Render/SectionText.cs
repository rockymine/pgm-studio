using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.Geom;
using PgmStudio.Geom.Render;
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
    public const char Schematic = 'M';
    public const char Spawn = 'S';
    public const char GoalMarker = '!';
    public const char Wool = 'W';
    public const char Prop = 'o';

    /// <summary>How many blocks behind the cut a projection looks at most.</summary>
    public const int MaxDepth = 16;

    private static readonly (char Glyph, string Name)[] Legend =
    [
        (Air, "air"), (Void, "void"), (Liquid, "liquid"), (Log, "log"), (LeafOrPlant, "leaf/plant"),
        (Bedrock, "bedrock"), (Ground, "ground"), (Storey, "storey"), (House, "house"), (Schematic, "schematic"),
        (Spawn, "spawn"), (GoalMarker, "destroyable/core/sky marker"), (Wool, "wool"), (Prop, "prop"),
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
            AnvilRegion.FromWorld(world), axis, from, to, at, Math.Clamp(depth, 0, MaxDepth));
        if (gathered.Count == 0) return null;

        var lowestFound = gathered.Values.SelectMany(stack => stack.Keys).Min();
        var highestFound = gathered.Values.SelectMany(stack => stack.Keys).Max();
        var lowest = yMin ?? Math.Max(0, lowestFound - 1);
        var highest = yMax ?? Math.Min(255, highestFound + 1);
        if (highest < lowest) (lowest, highest) = (highest, lowest);

        var topOnGround = HeightDifference.TopOnGround(provenance, PieceKinds.Snow);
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
            if (surface.TryGetValue(cell, out var top) && y < top) return Ground;

            if (byCell.TryGetValue(cell, out var segments))
                foreach (var segment in segments)
                    if (segment.Layer != groundLayer && y >= segment.YFloor && y < segment.YTop) return Storey;

            var owner = (provenance.BlockAt(cell.X, y, cell.Z)?.Piece ?? topOnGround(cell.X, cell.Z)?.Piece) is { } piece ? provenance.ThingOf(piece) : (PieceId?)null;
            if (owner?.Kind == PieceKinds.Spawn) return Spawn;
            if (owner?.Kind is PieceKinds.Destroyable or PieceKinds.Core or PieceKinds.Marker) return GoalMarker;
            if (owner?.Kind == PieceKinds.WoolRoom) return Wool;
            if (owner?.Kind == PieceKinds.Schematic) return Schematic;
            if (owner?.Built == true) return House;
            return Prop;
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

    private static Gathered Gather(IEnumerable<AnvilRegion.Chunk> chunks, SectionAxis axis, int rangeMin,
        int rangeMax, int fixedCoord, int depth)
    {
        var chunkList = chunks as ICollection<AnvilRegion.Chunk> ?? chunks.ToList();
        var loadedChunks = new HashSet<(int Cx, int Cz)>(chunkList.Select(chunk => (chunk.ChunkX, chunk.ChunkZ)));

        var columns = new Dictionary<int, Dictionary<int, (int Id, int Data, int Behind)>>();
        foreach (var chunk in chunkList)
            foreach (var block in AnvilRegion.Blocks(chunk))
            {
                var cut = axis == SectionAxis.AlongX ? block.X : block.Z;
                var behind = (axis == SectionAxis.AlongX ? block.Z : block.X) - fixedCoord;
                if (behind < 0 || behind > depth) continue;
                if (cut < rangeMin || cut > rangeMax) continue;
                if (!columns.TryGetValue(cut, out var stack)) columns[cut] = stack = [];
                if (!stack.TryGetValue(block.Y, out var standing) || behind < standing.Behind)
                    stack[block.Y] = (block.Id, block.Data, behind);
            }
        return new Gathered(columns, loadedChunks);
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
