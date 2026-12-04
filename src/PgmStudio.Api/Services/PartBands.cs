using PgmStudio.Contracts;
using PgmStudio.Data.Schema;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Houses;
using PgmStudio.Minecraft.Painting;
using PgmStudio.Vocabulary;

namespace PgmStudio.Api.Services;

/// <summary>One band of some part's stack, whichever table it was read out of: which part it belongs to,
/// where it sits in that part's stack (0 = nearest the part's own base), what it is laid in — one block or one
/// pattern (<see cref="Slots"/>) — and how many courses it runs.</summary>
public readonly record struct PartBand(string Part, int Ordinal, long? StyleId, SlotBlockDto? Block, int Thickness);

/// <summary>
/// Resolves a set of <see cref="PartBand"/> against the styles they bind — the one piece of logic a house,
/// a roof and a storey all need, written once because they are the same act. Rooms, roofs and storeys keep
/// separate band <em>tables</em> so each has a real foreign key to its owner, but a band means the same
/// thing in all three and a second copy of "resolve the stack" is how they would come to disagree.
/// </summary>
public sealed class PartBands(IReadOnlyList<PartBand> bands, IReadOnlyDictionary<long, StyleRow> bound)
{
    public static PartBands Of(IEnumerable<RoomStyleBandRow> rows, IReadOnlyDictionary<long, StyleRow> bound)
        => new([.. rows.Select(row => new PartBand(
            row.Part, row.Ordinal, row.StyleId, Slots.BlockOf(row.BlockId, row.BlockData, row.BlockLaid), row.Thickness))],
            bound);

    public static PartBands Of(IEnumerable<RoofStyleBandRow> rows, IReadOnlyDictionary<long, StyleRow> bound)
        => new([.. rows.Select(row => new PartBand(
            row.Part, row.Ordinal, row.StyleId, Slots.BlockOf(row.BlockId, row.BlockData, row.BlockLaid), row.Thickness))],
            bound);

    public static PartBands Of(IEnumerable<StoreyStyleBandRow> rows, IReadOnlyDictionary<long, StyleRow> bound)
        => new([.. rows.Select(row => new PartBand(
            row.Part, row.Ordinal, row.StyleId, Slots.BlockOf(row.BlockId, row.BlockData, row.BlockLaid), row.Thickness))],
            bound);

    /// <summary>The material a part that takes one rather than a stack resolves to — its first bound band —
    /// or null where nothing names it.</summary>
    public TerrainMaterial? Bound(string part) => bands
        .Where(band => band.Part == part)
        .OrderBy(band => band.Ordinal)
        .Select(Material)
        .FirstOrDefault(material => material is not null);

    /// <summary>The material a part takes, falling back where nothing names it.</summary>
    public TerrainMaterial Material(string part, TerrainMaterial fallback) => Bound(part) ?? fallback;

    /// <summary>A part's whole stack at the given extent, or <paramref name="fallback"/> re-extended where the
    /// part is unbound. Unbound keeps the built-in finish rather than resolving to nothing: a style overrides
    /// the parts it names and leaves the rest, which is what makes the level worth having for a part that only
    /// changes one thing.</summary>
    public RoomPart Stack(string part, int extent, RoomPart fallback)
    {
        var stack = bands
            .Where(band => band.Part == part)
            .OrderBy(band => band.Ordinal)
            .Select(band => Material(band) is { } material
                ? new Band(material, Math.Max(1, band.Thickness))
                : (Band?)null)
            .OfType<Band>()
            .ToList();
        return stack.Count == 0
            ? fallback with { Extent = Math.Max(1, extent) }
            : new RoomPart(new BandStack(stack), Math.Max(1, extent));
    }

    private TerrainMaterial? Material(PartBand band) => Slots.Resolve(band.Block, band.StyleId, bound);

    /// <summary>The bands of a save request that name a part this build knows, as rows of whatever table
    /// owns them. A part it does not know is dropped rather than stored: the part vocabulary is the contract,
    /// and a row naming a part nothing stamps is a row nothing can ever draw.</summary>
    public static IEnumerable<PartBand> Accepted(IEnumerable<RoomBandDto> bands)
        => bands
            .Where(band => RoomParts.All.Contains(band.Part) && (band.StyleId != 0 || band.Block is not null))
            .Select(band => new PartBand(
                band.Part, band.Ordinal, band.StyleId == 0 ? null : band.StyleId, band.Block,
                Math.Max(1, band.Thickness)));
}
