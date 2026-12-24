using PgmStudio.Client.Components;
using PgmStudio.Contracts;

namespace PgmStudio.Client.Features.Library;

/// <summary>An editor of a draft whose parts each take a stack of bands, in order from the first.</summary>
public abstract class BandEditor : DraftEditor
{
    private static readonly SlotBlockDto NewBand = new(1, 0, Laid: false);

    /// <summary>Every band of the open draft, whichever part it is on.</summary>
    protected abstract IReadOnlyList<RoomBandDto> Bindings { get; }

    /// <summary>Puts new bands on the open draft and draws its picture.</summary>
    protected abstract Task Rebind(IReadOnlyList<RoomBandDto> bands);

    /// <summary>One part's bands in stack order.</summary>
    protected List<RoomBandDto> Bands(string part) => [.. Bindings.Where(band => band.Part == part).OrderBy(band => band.Ordinal)];

    protected Task AddBand(string part)
    {
        var stack = Bands(part);
        return WriteBands(part, [.. stack, new RoomBandDto(part, stack.Count, 0, NewBand, 1)]);
    }

    protected Task RemoveBand(string part, int ordinal)
        => WriteBands(part, [.. Bands(part).Where(band => band.Ordinal != ordinal)]);

    protected Task BindBand(string part, int ordinal, SlotFill fill)
        => fill.Bound
            ? EditBand(part, ordinal, band => band with { StyleId = fill.StyleId, Block = fill.Block })
            : RemoveBand(part, ordinal);

    protected Task SetBandHeight(string part, int ordinal, double value)
        => EditBand(part, ordinal, band => band with { Thickness = Math.Max(1, (int)value) });

    private Task EditBand(string part, int ordinal, Func<RoomBandDto, RoomBandDto> edit)
        => WriteBands(part, [.. Bands(part).Select(band => band.Ordinal == ordinal ? edit(band) : band)]);

    private Task WriteBands(string part, IReadOnlyList<RoomBandDto> stack)
    {
        var renumbered = stack.Select((band, at) => band with { Part = part, Ordinal = at });
        return Rebind([.. Bindings.Where(band => band.Part != part).Concat(renumbered)]);
    }

    /// <summary>What fills a part that takes one material; none where the part keeps the built-in finish.</summary>
    protected SlotFill Single(string part)
        => Bands(part).FirstOrDefault() is { } band ? new SlotFill(band.StyleId, band.Block) : SlotFill.None;

    protected Task BindSingle(string part, SlotFill fill)
        => WriteBands(part, fill.Bound ? [new RoomBandDto(part, 0, fill.StyleId, fill.Block, 1)] : []);
}
