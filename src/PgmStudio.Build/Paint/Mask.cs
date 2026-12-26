using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.World;

namespace PgmStudio.Build.Paint;

/// <summary>One block position a mask is asked about.</summary>
/// <param name="Cell">The column it stands in.</param>
/// <param name="Sample">The column its noise is read at.</param>
/// <param name="Top">The top course of the column's ground.</param>
/// <param name="Depth">How many courses it lies under that top.</param>
/// <param name="Slope">The ground's degrees, or null where nobody read them.</param>
/// <param name="There">The block standing at the position.</param>
/// <param name="Below">The block under the position.</param>
/// <param name="Around">What lies round it, or null where no mask looks there.</param>
public readonly record struct MaskPosition(Column Cell, Column Sample, int Top, int Depth = 0,
    int? Slope = null, (int Id, int Data) There = default, (int Id, int Data) Below = default, MaskSurroundings? Around = null)
{
    /// <summary>The course of the position.</summary>
    public int Y => Top - Depth;

    /// <summary>The position at another course of the column, with the blocks that stand there; it has to know its surroundings.</summary>
    public MaskPosition At(int course) => this with
    {
        Depth = Top - course,
        There = BlockRead.Of(Around!.World, Cell.X, course, Cell.Z).Block,
        Below = BlockRead.Of(Around.World, Cell.X, course - 1, Cell.Z).Block,
    };
}

/// <summary>What lies round a position, for masks that look there.</summary>
/// <param name="World">The world it stands in.</param>
/// <param name="SampleOf">The column whose noise a column shares.</param>
/// <param name="Held">Whether a block stays as it is, or null for none.</param>
/// <param name="Record">What each piece laid, or null where nobody owns a block.</param>
/// <param name="PlacesOf">The blocks each piece of an id laid or cleared, or null where ids are not known.</param>
public sealed record MaskSurroundings(IBlockSource World, Func<int, int, Column> SampleOf, Func<BlockPlace, bool>? Held = null, WorldProvenance? Record = null,
    Func<string, IReadOnlyDictionary<Column, CourseSet>>? PlacesOf = null);

/// <summary>Says yes or no for a block position: whether anything is laid there.</summary>
public abstract record Mask
{
    /// <summary>Whether the position may be laid on.</summary>
    public abstract bool Holds(in MaskPosition position);

    /// <summary>The mask as a piece turned by <paramref name="turn"/> asks it.</summary>
    public virtual Mask Turned(Turn turn) => this;

    /// <summary>The mask for one laying: what it looks for is read once, so a block laid meanwhile changes no answer.</summary>
    public virtual Mask Read(MaskSurroundings around) => this;

    /// <summary>Whether every one of <paramref name="masks"/> holds, which an empty list does.</summary>
    public static bool AllHold(IReadOnlyList<Mask> masks, in MaskPosition position)
    {
        for (var index = 0; index < masks.Count; index++)
            if (!masks[index].Holds(in position)) return false;
        return true;
    }
}

/// <summary>Ground within a span of degrees.</summary>
/// <param name="Above">Steeper than this, or null for any.</param>
/// <param name="UpTo">At most this steep, or null for any.</param>
public sealed record SlopeMask(int? Above = null, int? UpTo = null) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        (Above is null || position.Slope > Above) && (UpTo is null || position.Slope <= UpTo);
}

/// <summary>Blocks within a span of heights, both ends included.</summary>
/// <param name="From">The lowest course, or null for any.</param>
/// <param name="To">The highest course, or null for any.</param>
public sealed record HeightMask(int? From = null, int? To = null) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        (From is null || position.Y >= From) && (To is null || position.Y <= To);
}

/// <summary>Courses of the ground counted from its top, which is course 1.</summary>
/// <param name="From">The first course, or null for the top.</param>
/// <param name="To">The last course, or null for the whole column.</param>
public sealed record DepthMask(int? From = null, int? To = null) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        (From is null || position.Depth + 1 >= From) && (To is null || position.Depth + 1 <= To);
}

/// <summary>A set of columns.</summary>
/// <param name="Cells">The columns that may be laid on.</param>
public sealed record CellsMask(IReadOnlySet<Column> Cells) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) => Cells.Contains(position.Cell);
}

/// <summary>The blocks standing at a position or under it.</summary>
/// <param name="Blocks">The blocks that pass; one without data passes in every variant.</param>
/// <param name="Below">Whether the block under the position is asked.</param>
/// <param name="Not">Whether every other block passes instead.</param>
public sealed record BlockMask(IReadOnlyList<(int Id, int? Data)> Blocks, bool Below = false, bool Not = false) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position)
    {
        var (id, data) = Below ? position.Below : position.There;
        for (var index = 0; index < Blocks.Count; index++)
            if (Blocks[index].Id == id && (Blocks[index].Data ?? data) == data) return !Not;
        return Not;
    }
}

/// <summary>Blocks by what stands at them or near them.</summary>
/// <param name="Blocks">The blocks that are looked for; one without data stands for every variant.</param>
/// <param name="Of">The id whose blocks are looked for instead, or null.</param>
/// <param name="Side">Where the block stands, seen from the position.</param>
/// <param name="Within">How many blocks away it may stand, middle to middle.</param>
/// <param name="Not">Whether the positions without such a block pass instead.</param>
public sealed record NearMask(IReadOnlyList<(int Id, int? Data)> Blocks, string? Of = null, MaskSide Side = MaskSide.At, double Within = 1, bool Not = false) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) => Read(position.Around!).Holds(in position);

    /// <inheritdoc/>
    public override Mask Read(MaskSurroundings around)
    {
        var places = Of is { } id ? around.PlacesOf?.Invoke(id) ?? new Dictionary<Column, CourseSet>() : null;
        bool Found(BlockRead block) => places is null
            ? Blocks.Any(wanted => wanted.Id == block.Id && (wanted.Data ?? block.Data) == block.Data)
            : places.TryGetValue((block.At.X, block.At.Z), out var courses) && courses.Contains(block.At.Y);
        return new Looked(this, Found, places, []);
    }

    private sealed record Looked(NearMask Stated, Func<BlockRead, bool> Found, IReadOnlyDictionary<Column, CourseSet>? Places, Dictionary<Column, (CourseSet Found, CourseSet? Near)> Seen) : Mask
    {
        public override bool Holds(in MaskPosition position)
        {
            var (world, cell, y, within) = (position.Around!.World, position.Cell, position.Y, (int)Stated.Within);
            var holds = Stated.Side switch
            {
                MaskSide.At => Found(BlockRead.Of(world, cell.X, y, cell.Z)),
                MaskSide.Above => Cover.Above(world, cell.X, y, cell.Z, block => !Found(block), within).Until is not null,
                MaskSide.Below => Cover.Below(world, cell.X, y, cell.Z, block => !Found(block), within).Until is not null,
                _ => NearTo(world, cell).Contains(y),
            };
            return holds != Stated.Not;
        }

        private CourseSet NearTo(IBlockSource world, Column cell)
        {
            if (Seen.TryGetValue(cell, out var seen) && seen.Near is { } known) return known;
            var near = default(CourseSet);
            foreach (var beside in cell.Within((int)Stated.Within).CellsAlongZ())
            {
                var across = beside.DistanceTo(cell);
                if (across > Stated.Within) continue;
                var found = FoundIn(world, beside);
                var up = Stated.Side == MaskSide.Around ? (int)Math.Sqrt(Stated.Within * Stated.Within - across * across + 1e-9) : 0;
                var (higher, lower) = (found, found);
                for (var step = 0; step < up; step++) (higher, lower) = (higher.Union(higher.Up()), lower.Union(lower.Down()));
                near = near.Union(higher).Union(lower);
            }
            Seen[cell] = (FoundIn(world, cell), near);
            return near;
        }

        private CourseSet FoundIn(IBlockSource world, Column cell)
        {
            if (Places is not null) return Places.GetValueOrDefault(cell);
            if (Seen.TryGetValue(cell, out var seen)) return seen.Found;
            var found = default(CourseSet);
            for (var y = 0; y < VoxelWorld.MaxHeight; y++)
                if (Found(BlockRead.Of(world, cell.X, y, cell.Z))) found = found.With(y);
            Seen[cell] = (found, null);
            return found;
        }
    }
}

/// <summary>Places whose value of a field lies in a span, both ends included.</summary>
/// <param name="Field">The value at x, y and z.</param>
/// <param name="From">The lowest value, or null for any.</param>
/// <param name="To">The highest value, or null for any.</param>
public sealed record FieldMask(Func<int, int, int, double> Field, double? From = null, double? To = null) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position)
    {
        var value = Field(position.Sample.X, position.Y, position.Sample.Z);
        return (From is null || value >= From) && (To is null || value <= To);
    }
}

/// <summary>The pieces that own the block at a position or under it.</summary>
/// <param name="Kinds">The kinds that pass; null passes where nobody owns the block.</param>
/// <param name="Below">Whether the block under the position is asked.</param>
public sealed record OwnerMask(IReadOnlyList<string?> Kinds, bool Below = false) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        Kinds.Contains(position.Around!.Record?.BlockAt(position.Cell.X, Below ? position.Y - 1 : position.Y, position.Cell.Z)?.Piece.Kind);
}

/// <summary>The block one step beside a position.</summary>
/// <param name="Step">The step to it.</param>
/// <param name="Blocks">The blocks that pass; one without data passes in every variant.</param>
/// <param name="Not">Whether every other block passes instead.</param>
public sealed record BesideMask(BlockStep Step, IReadOnlyList<(int Id, int? Data)> Blocks, bool Not = false) : Mask
{
    private readonly BlockMask _beside = new(Blocks, Not: Not);

    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position)
    {
        var (x, y, z) = Step.From(new BlockPlace(position.Cell.X, position.Y, position.Cell.Z));
        return _beside.Holds(position with { There = BlockRead.Of(position.Around!.World, x, y, z).Block });
    }

    /// <inheritdoc/>
    public override Mask Turned(Turn turn) => turn.Direction(Step.X, Step.Z) is var (x, z) ? this with { Step = Step with { X = x, Z = z } } : this;
}

/// <summary>Blocks that no piece and no protected ground holds.</summary>
public sealed record UnheldMask : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        position.Around!.Held?.Invoke(new BlockPlace(position.Cell.X, position.Y, position.Cell.Z)) != true;
}

/// <summary>Positions with nothing solid at any of their four sides.</summary>
/// <param name="Open">The blocks that count as nothing, beside air.</param>
public sealed record OpenSidesMask(BlockTag Open) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position)
    {
        var (world, y) = (position.Around!.World, position.Y);
        return position.Cell.Beside().All(side => BlockRead.Of(world, side.X, y, side.Z) is var block && (block.IsAir || block.Is(Open)));
    }
}

/// <summary>Patches of value noise, blended at any point.</summary>
/// <param name="Cell">The width of a patch in blocks.</param>
/// <param name="Above">The share the noise must read above.</param>
/// <param name="Seed">The noise row.</param>
public sealed record NoiseMask(double Cell, double Above, int Seed = 1) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position)
    {
        var middle = position.Sample.Centre;
        return 0.5 + 0.5 * ValueNoise.Fractal(middle[0], middle[1], Cell, 2, Seed) > Above;
    }
}

/// <summary>Patches of layered pattern noise.</summary>
/// <param name="Share">The share of the field's range that passes, from its top.</param>
/// <param name="Scale">The width of a patch in blocks.</param>
/// <param name="Seed">The field's seed.</param>
public sealed record PatchMask(double Share, int Scale, uint Seed) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        PatternNoise.Fbm(position.Sample.X, position.Sample.Z, Seed, Scale, 2) > 1 - Share;
}

/// <summary>Single columns drawn one by one.</summary>
/// <param name="Share">The share of columns that pass.</param>
/// <param name="Seed">The draw's seed.</param>
public sealed record DrawMask(double Share, uint Seed) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        PatternNoise.Unit(position.Sample.X, position.Sample.Z, Seed) < Share;
}

/// <summary>Single columns drawn one by one, of which no two lie side by side.</summary>
/// <param name="Share">The share of columns drawn, neighbours included.</param>
/// <param name="Seed">The draw's seed.</param>
public sealed record LoneDrawMask(double Share, uint Seed) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position)
    {
        var (sample, sampleOf) = (position.Sample, position.Around!.SampleOf);
        var mine = Drawn(sample);
        return mine < Share && !position.Cell.Beside().Select(beside => sampleOf(beside.X, beside.Z))
            .Any(beside => beside != sample && Drawn(beside) is var other && other < Share && other <= mine);
    }

    private double Drawn(Column sample) => PatternNoise.Unit(sample.X, sample.Z, Seed);
}
