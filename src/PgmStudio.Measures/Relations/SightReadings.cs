using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

internal static class SightReadings
{
    internal static IEnumerable<Reading>? ToOpenSky(Space space, Subject subject, Other? against, int broken)
    {
        if (Lookout.Of(space, subject) is not { } sought) return null;
        var step = sought.Roof is { } roof ? Laying(space, [roof]) : null;
        return
        [
            new(sought.Outlook.SkyWalk is not null, sought.Outlook.SkyWalk, [.. sought.Box.Blocks()], Step: step,
                Says: sought.Outlook.SkyWalk is { } walked ? $"{walked} blocks walked to open sky" : "no open sky is walked to"),
        ];
    }

    internal static IEnumerable<Reading>? Around(Space space, Subject subject, Other? against, int broken) =>
        Lookout.Of(space, subject) is { Outlook: { Around: > 0 } outlook } sought
            ? [new(Value: outlook.Seen, Where: [.. sought.Box.Blocks()], Step: Laying(space, outlook.Hiders),
                Says: $"seen from {outlook.Seen:P0} of the ground within {Minecraft.Movement.Outlook.Reach} blocks walked")]
            : null;

    internal static IEnumerable<Reading>? Ahead(Space space, Subject subject, Other? against, int broken) =>
        Lookout.Of(space, subject) is { } sought && Lookout.Approaches(space, subject, against!.Word) is { Count: > 0 } approaches
            ? approaches.Select(approach => new Reading(approach.Seen is not null, approach.Seen, [.. sought.Box.Blocks()],
                Against: approach.From.Subject, Step: Laying(space, approach.Hiders),
                Says: approach.Seen is { } seen
                    ? $"{approach.From.Team} first sees it ahead {seen:P0} of the way along its {approach.Length} block walk"
                    : $"{approach.From.Team} never sees it ahead on its {approach.Length} block walk"))
            : null;

    internal static IEnumerable<Reading>? Platform(Space space, Subject subject, Other? against, int broken)
    {
        if (Lookout.Rise(space, subject) is not { } rise) return null;
        if (rise.Rise < Lookout.RaisedFrom) return [];
        var (box, seat, _, _) = Lookout.Of(space, subject)!;
        return
        [
            new(Value: rise.Platform, Where: [.. box.Blocks()], Step: Laying(space, [(seat.X, seat.Y - 1, seat.Z)]),
                Says: $"{rise.Rise} blocks over the ground round it with {rise.Platform} level columns"),
        ];
    }

    private static string? Laying(Space space, IEnumerable<BlockPlace> blocks) =>
        blocks.Select(block => space.Record.BlockAt(block.X, block.Y, block.Z)?.Laid.Name).OfType<string>()
            .GroupBy(step => step).OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal).FirstOrDefault()?.Key;
}
