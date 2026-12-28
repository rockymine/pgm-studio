using Palette = PgmStudio.Minecraft.Palette.Blocks;
using PgmStudio.Build.Place;
using PgmStudio.Fields.Noise;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Masks;

/// <summary>One block position a mask is asked about.</summary>
/// <param name="Cell">The column it stands in.</param>
/// <param name="Sample">The column its noise is read at.</param>
/// <param name="Top">The top course of the column's ground.</param>
/// <param name="Depth">How many courses it lies under that top.</param>
/// <param name="Slope">The ground's degrees, or null where nobody read them.</param>
/// <param name="There">The block standing at the position.</param>
/// <param name="Below">The block under the position.</param>
/// <param name="Around">What lies round it, or null where no mask looks there.</param>
/// <param name="Thing">The courses of an asked thing, else null.</param>
public readonly record struct MaskPosition(Column Cell, Column Sample, int Top, int Depth = 0,
    int? Slope = null, (int Id, int Data) There = default, (int Id, int Data) Below = default, MaskSurroundings? Around = null, (int From, int To, int Lowest)? Thing = null)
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

/// <summary>What the surroundings masks read.</summary>
/// <param name="World">The world it stands in.</param>
/// <param name="SampleOf">The column whose noise a column shares.</param>
/// <param name="Held">Whether a block stays as it is, or null for none.</param>
/// <param name="Record">What each piece laid, or null where nobody owns a block.</param>
/// <param name="PlacesOf">Blocks of an id and its named parts, or null.</param>
/// <param name="Stands">Which columns hold what a word names, or null.</param>
public sealed record MaskSurroundings(IBlockSource World, Func<int, int, Column> SampleOf, Func<BlockPlace, bool>? Held = null, WorldProvenance? Record = null,
    Func<string, IReadOnlyList<string>?, IReadOnlyDictionary<Column, CourseSet>>? PlacesOf = null,
    Func<string, IReadOnlyList<string>?, CourseSet, int, Func<Column, (bool Holds, PieceId? Piece)>>? Stands = null);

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

/// <summary>Ground within a span of degrees, both ends included.</summary>
/// <param name="From">The least degrees that pass, or null for any.</param>
/// <param name="To">The most degrees that pass, or null for any.</param>
public sealed record SlopeMask(int? From = null, int? To = null) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        (From is null || position.Slope >= From) && (To is null || position.Slope <= To);
}

/// <summary>Blocks within a span of heights, both ends included.</summary>
/// <param name="From">The lowest course, or null for any.</param>
/// <param name="To">The highest course, or null for any.</param>
public sealed record HeightMask(int? From = null, int? To = null) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        (From is null || position.Y >= From) && (To is null || position.Y <= To);

    /// <summary>The same span counted from course <paramref name="floor"/>.</summary>
    public HeightMask Over(int floor) => new(From + floor, To + floor);
}

/// <summary>Courses of the ground counted from its top, which is course 1.</summary>
/// <param name="From">The first course, or null for the top.</param>
/// <param name="To">The last course, or null for the whole column.</param>
public sealed record DepthMask(int? From = null, int? To = null) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) =>
        position.Depth >= 0 && (From is null || position.Depth + 1 >= From) && (To is null || position.Depth + 1 <= To);
}

/// <summary>A set of columns.</summary>
/// <param name="Cells">The columns that may be laid on.</param>
public sealed record CellsMask(IReadOnlySet<Column> Cells) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) => Cells.Contains(position.Cell);
}

/// <summary>Blocks by what stands at them or near them.</summary>
/// <param name="Blocks">The blocks that are looked for, none for any.</param>
/// <param name="Of">The id whose blocks alone are looked for, or null.</param>
/// <param name="Side">Where the block stands, seen from the position.</param>
/// <param name="Within">The farthest it stands, measured between middles.</param>
/// <param name="Not">Whether the positions without such a block pass instead.</param>
/// <param name="Parts">The parts of <paramref name="Of"/> that count, or null for all of it.</param>
public sealed record BlockMask(IReadOnlyList<(int Id, int? Data)> Blocks, string? Of = null, string Side = MaskSides.At, double Within = 1, bool Not = false, IReadOnlyList<string>? Parts = null) : Mask
{
    /// <summary>Whether the mask passes where air stands at the position itself.</summary>
    public bool TakesAir => this is { Not: false, Side: MaskSides.At } && Blocks.Any(block => block.Id == Palette.Air);

    /// <summary>Whether the mask looks on one side for a block that is not air.</summary>
    public bool FindsSupport => !Not && Side is not (MaskSides.At or MaskSides.Across) && (Blocks.Count == 0 || Blocks.Any(block => block.Id != Palette.Air));

    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) => this switch
    {
        { Of: null, Side: MaskSides.At } => IsWanted(position.There.Id, position.There.Data) != Not,
        { Of: null, Side: MaskSides.Below, Within: 1 } => IsWanted(position.Below.Id, position.Below.Data) != Not,
        _ => Read(position.Around!).Holds(in position),
    };

    /// <inheritdoc/>
    public override Mask Read(MaskSurroundings around)
    {
        if (this is { Of: null, Side: MaskSides.At } or { Of: null, Side: MaskSides.Below, Within: 1 }) return this;
        if (Side == MaskSides.Across) return new Reached(this, Of, around.Stands, []);
        var places = Of is { } id ? around.PlacesOf?.Invoke(id, Parts) ?? new Dictionary<Column, CourseSet>() : null;
        bool Found(BlockRead block) => (places is null || places.TryGetValue((block.At.X, block.At.Z), out var courses) && courses.Contains(block.At.Y))
            && (Blocks.Count == 0 && Of is not null || IsWanted(block.Id, block.Data));
        return new Looked(this, Found, places, []);
    }

    private bool IsWanted(int id, int data)
    {
        for (var index = 0; index < Blocks.Count; index++)
            if (Blocks[index].Id == id && (Blocks[index].Data is not { } kind || kind == (Palette.HasKinds(id) ? Palette.KindOf(id, data) : data))) return true;
        return false;
    }

    private sealed record Reached(BlockMask Stated, string? Named, Func<string, IReadOnlyList<string>?, CourseSet, int, Func<Column, (bool Holds, PieceId? Piece)>>? Stands,
        Dictionary<(int From, int To, int Lowest), Func<Column, (bool Holds, PieceId? Piece)>> Seen) : Mask
    {
        public override bool Holds(in MaskPosition position)
        {
            if (Named is null || Stands is null) return Stated.Not;
            var courses = position.Thing ?? (position.Y, position.Y + 1, 0);
            if (!Seen.TryGetValue(courses, out var holding)) Seen[courses] = holding = Stands(Named, Stated.Parts, CourseSet.Span(courses.Item1, courses.Item2), courses.Item3);
            return Distance.Across([position.Cell], holding, (int)Stated.Within) is not null != Stated.Not;
        }
    }

    private sealed record Looked(BlockMask Stated, Func<BlockRead, bool> Found, IReadOnlyDictionary<Column, CourseSet>? Places, Dictionary<Column, (CourseSet Found, CourseSet? Near)> Seen) : Mask
    {
        public override bool Holds(in MaskPosition position)
        {
            var (world, cell, y, within) = (position.Around!.World, position.Cell, position.Y, (int)Stated.Within);
            var holds = Stated.Side switch
            {
                MaskSides.At => Found(BlockRead.Of(world, cell.X, y, cell.Z)),
                MaskSides.Above => Cover.Above(world, cell.X, y, cell.Z, block => !Found(block), within).Until is not null,
                MaskSides.Below => Cover.Below(world, cell.X, y, cell.Z, block => !Found(block), within).Until is not null,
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
                if (beside.DistanceTo(cell) > Stated.Within) continue;
                var found = FoundIn(world, beside);
                var (higher, lower) = (found, found);
                for (var step = 1; Stated.Side == MaskSides.Around && new BlockPlace(beside.X, step, beside.Z).DistanceTo(new BlockPlace(cell.X, 0, cell.Z)) <= Stated.Within; step++) (higher, lower) = (higher.Union(higher.Up()), lower.Union(lower.Down()));
                near = near.Union(higher).Union(lower);
            }
            Seen[cell] = (FoundIn(world, cell), near);
            return near;
        }

        private CourseSet FoundIn(IBlockSource world, Column cell)
        {
            if (Seen.TryGetValue(cell, out var seen)) return seen.Found;
            var found = default(CourseSet);
            foreach (var y in (Places is null ? CourseSet.Span(0, VoxelWorld.MaxHeight - 1) : Places.GetValueOrDefault(cell)).Courses())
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

/// <summary>Clumps of cover, thinner on ground that takes less.</summary>
/// <param name="Coverage">The share of the columns that pass on fertile ground.</param>
/// <param name="Scale">The width of a clump in blocks.</param>
/// <param name="Octaves">The layers of noise a clump is made of.</param>
/// <param name="Seed">The clumps' seed.</param>
public sealed record ClumpMask(double Coverage, int Scale, int Octaves, uint Seed) : Mask
{
    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position)
    {
        var (x, z) = position.Sample;
        var share = Math.Clamp(Coverage * PlantPalette.SoilShare(position.Below.Id, position.Below.Data), 0, 1);
        var clump = PatternNoise.Field(x, z, Seed, Scale, Octaves, PatternNoise.NoiseShape.Plain);
        return PatternNoise.Unit(x, z, Seed + 17) < share + Math.Min(share, 1 - share) * (clump - 0.5);
    }
}

/// <summary>Ground no other prop claims, and water a fluid shares with flora.</summary>
/// <param name="Claims">Who holds the ground.</param>
public sealed record ClaimMask(GroundClaims.LayerClaims Claims) : Mask
{
    private static readonly BlockGroup Water = BlockGroups.Named(BlockGroups.Water)!;

    /// <inheritdoc/>
    public override bool Holds(in MaskPosition position) => Claims.At(position.Cell.X, position.Cell.Z) is not { } holder
        || (holder.Kind == ClaimKind.Fluid && Water.Holds(position.Below.Id, position.Below.Data));
}
