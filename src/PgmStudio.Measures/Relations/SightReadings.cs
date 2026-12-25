using PgmStudio.Geom;
using PgmStudio.World;

namespace PgmStudio.Measures;

internal static class SightReadings
{
    internal static IEnumerable<Reading>? ToOpenSky(Space space, Subject subject, Other? against, int broken)
    {
        if (Lookout.Of(space, subject) is not { } sought) return null;
        return
        [
            new(sought.Outlook.SkyWalk is not null, sought.Outlook.SkyWalk, [.. sought.Box.Blocks()], InTheWay: sought.Roof is { } roof ? [roof] : null,
                Says: sought.Outlook.SkyWalk is { } walked ? $"{walked} blocks walked to open sky" : "no open sky is walked to"),
        ];
    }

    internal static IEnumerable<Reading>? Around(Space space, Subject subject, Other? against, int broken) =>
        Lookout.Of(space, subject) is { Outlook: { Around: > 0 } outlook } sought
            ? [new(Value: outlook.Seen, Where: [.. sought.Box.Blocks()], InTheWay: outlook.Hiders,
                Says: $"seen from {outlook.Seen:P0} of the ground within {Minecraft.Movement.Outlook.Reach} blocks walked")]
            : null;

    internal static IEnumerable<Reading>? Ahead(Space space, Subject subject, Other? against, int broken) =>
        Lookout.Of(space, subject) is { } sought && Lookout.Approaches(space, subject, against!.Word) is { Count: > 0 } approaches
            ? approaches.Select(approach => new Reading(approach.SeenAhead is not null, approach.SeenAhead, [.. sought.Box.Blocks()],
                Against: approach.From.Subject, InTheWay: approach.Hiders,
                Says: approach.SeenAhead is { } seen
                    ? $"{approach.From.Team} first sees it ahead {seen:P0} of the way along its {approach.Length} block walk"
                    : $"{approach.From.Team} never sees it ahead on its {approach.Length} block walk"))
            : null;

    internal static IEnumerable<Reading>? Platform(Space space, Subject subject, Other? against, int broken)
    {
        if (Lookout.Rise(space, subject) is not { } rise) return null;
        if (rise.Rise < Lookout.RaisedFrom) return null;
        var (box, seat, _, _) = Lookout.Of(space, subject)!;
        return
        [
            new(Value: rise.Platform, Where: [.. box.Blocks()], InTheWay: [(seat.X, seat.Y - 1, seat.Z)],
                Says: $"{rise.Rise} blocks over the ground round it with {rise.Platform} level columns"),
        ];
    }
}
