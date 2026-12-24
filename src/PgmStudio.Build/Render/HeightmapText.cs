using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.Geom.Render;
using PgmStudio.World;

namespace PgmStudio.Build.Render;

/// <summary>The ground sampled one block per square of <see cref="Every"/>, with what stands on it, for a <see cref="TextGrid"/>.</summary>
public sealed record SampledCells
{
    private const int Coarsest = 8;

    private readonly Frame _frame;

    private SampledCells(ColumnRect extent, int every)
    {
        (Every, _frame) = (Math.Clamp(every, 1, Coarsest), new Frame((extent.MinX, extent.MinZ)));
        Cells = ColumnRect.Around([CellOf((extent.MinX, extent.MinZ)), CellOf((extent.LastX, extent.LastZ))]);
    }

    /// <summary>The cells over a surface that holds at least one column.</summary>
    public static SampledCells Of(IReadOnlyDictionary<Column, int> surface, int every) => new(ColumnRect.Around(surface.Keys), every);

    /// <summary>The blocks a cell is across.</summary>
    public int Every { get; }

    /// <summary>The cells, counted from 0, 0.</summary>
    public ColumnRect Cells { get; }

    /// <summary>The block the first cell samples.</summary>
    public Column First => _frame.Origin;

    /// <summary>The first and last block sampled on each axis, as the title of a text grid ends.</summary>
    public string Extent
    {
        get
        {
            var last = Block((Cells.LastX, Cells.LastZ));
            return $"x {First.X}..{last.X} across, z {First.Z}..{last.Z} down\n";
        }
    }

    /// <summary>The block a cell samples.</summary>
    public Column Block(Column cell) => _frame.ToMap(cell.FirstBlock(Every));

    /// <summary>The cell a block lies in, inside <see cref="Cells"/> or not.</summary>
    public Column CellOf(Column block)
    {
        var local = _frame.ToLocal(block);
        return Column.CellHolding(local.X, local.Z, Every);
    }

    /// <summary>Prints the spawn point and the goals over the cells they lie in.</summary>
    public void Mark(char[] glyphs, IReadOnlyList<(string Kind, int X, int Z)> markers)
    {
        foreach (var marker in markers)
            if (CellOf((marker.X, marker.Z)) is var cell && Cells.Contains(cell))
                glyphs[Cells.IndexOf(cell)] = marker.Kind == PieceKinds.Spawn ? '@' : '!';
    }

    /// <summary>Writes one character a cell under a ruler, each row opened with its z.</summary>
    public void Write(System.Text.StringBuilder text, char[] glyphs) =>
        TextGrid.Frame(text, First.X, First.Z, Cells.Width, Cells.Depth, Every, (col, row) => glyphs[Cells.IndexOf((col, row))]);

    /// <summary>What a text grid prints over ground that carries a house or a fluid, or null for open ground.</summary>
    public static Func<Column, char?> Standing(WorldProvenance provenance)
    {
        var topOnGround = HeightDifference.TopOnGround(provenance, PieceKinds.Snow);
        return block => topOnGround(block.X, block.Z)?.Piece switch
        {
            { Built: true } => 'H',
            { Kind: PieceKinds.Fluid } => '~',
            _ => null,
        };
    }
}

/// <summary>The ground height as characters, one band per sampled cell, with houses, fluids, spawns and goals printed over it.</summary>
public static class HeightmapText
{
    private const int Bands = 36;

    /// <summary>The heights as text, or null where the board has no ground column.</summary>
    public static string? Render(IReadOnlyDictionary<Column, int> surface, WorldProvenance provenance,
        IReadOnlyList<(string Kind, int X, int Z)> markers, int every)
    {
        if (surface.Count == 0) return null;
        var sampled = SampledCells.Of(surface, every);
        int low = surface.Values.Min(), high = surface.Values.Max();
        var band = Math.Max(1, (int)Math.Ceiling((high - low + 1) / (double)Bands));

        var standing = SampledCells.Standing(provenance);
        char[] glyphs =
        [
            .. sampled.Cells.Cells().Select(sampled.Block).Select(block => standing(block)
                ?? (surface.TryGetValue(block, out var elevation) ? TextGrid.Base36(Math.Min(Bands - 1, (elevation - low) / band)) : ' ')),
        ];
        sampled.Mark(glyphs, markers);

        var text = new System.Text.StringBuilder();
        text.Append($"HEIGHTMAP  1 char = {sampled.Every}x{sampled.Every} blocks (the top-left block of each)  ")
            .Append(sampled.Extent);
        text.Append($"KEY  char = ground height above y{low} in bands of {band} block(s): ")
            .Append($"0 = y{low}..{low + band - 1}, 1 = …; H house or hall  ~ water or lava  @ spawn point  ")
            .Append("! goal  space = void\n");
        sampled.Write(text, glyphs);
        text.Append($"low y{low}, high y{high}, range {high - low}\n");
        return text.ToString();
    }
}
