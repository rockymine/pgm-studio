using PgmStudio.Geom;
using PgmStudio.Vocabulary;

namespace PgmStudio.Measures;

/// <summary>Reads what lies under the ground, the monuments and the underground sections of a map.</summary>
internal static class UndergroundReadings
{
    internal static IEnumerable<Reading>? UnderWoolMonuments(Space space, Subject map, Other? against, int broken)
    {
        if (space is not { Standing: { } standing, Layout.Layers: { } layers }) return null;
        var land = VoidCover.Land(layers);
        return
        [
            .. from wool in standing.Intent.Wools ?? []
               from monument in standing.MonumentsOf(wool)
               let block = Space.BlockHolding(monument.Location)
               let held = land.Contains(block.Column)
               select new Reading(Value: held ? 1 : 0, Where: [block], Subject: Subject.Region(wool.Owner),
                   Says: $"the monument of '{monument.Team}' for its wool has {(held ? "ground" : "void")} under it at ({block.X}, {block.Z})"),
        ];
    }

    internal static IEnumerable<Reading>? BareBedrock(Space space, Subject map, Other? against, int broken)
    {
        if (space.World is not { } world) return null;
        var besides = (map.Without ?? []).SelectMany(kind => Subject.Columns(space.Record, kind)).ToHashSet();
        return VoidCover.BareBedrock(world, besides).Select(patch => (Patch: patch, Box: patch.Bounds)).Select(bare => new Reading(Value: bare.Patch.Count,
            Where: [.. bare.Patch.Select(column => new BlockPlace(column.X, 0, column.Z))],
            Says: $"{Wording.Count(bare.Patch.Count, "column")} from ({bare.Box.MinX}, {bare.Box.MinZ}) to ({bare.Box.LastX}, {bare.Box.LastZ}) hold bedrock at y 0 and nothing over it"));
    }

    internal static IEnumerable<Reading>? Unmarked(Space space, Subject map, Other? against, int broken) =>
        space is not { World: { } world, Layout: { Layers: not null } stated } ? null
        : VoidCover.Unmarked(world, stated).Select(read => new Reading(Value: read.OverVoid.Count, Where: read.OverVoid, Subject: Subject.Region(read.Layer.Name),
            Says: $"{Wording.Count(read.OverVoid.Count, "column")} of its ground have nothing at y 0 under them"
                + (read.OverVoid is [var first, ..] ? $", first at ({first.X}, 0, {first.Z}) under ground from y {first.Y}" : "")));

    internal static IEnumerable<Reading>? BarePlate(Space space, Subject map, Other? against, int broken) => Platformed(space, platform =>
        (platform.Bare, $"{platform.Bare.Count} of the {Wording.Count(platform.Plate.Width * platform.Plate.Depth, "block")} of its plate at y {platform.Plate.MinY} are no bedrock"));

    internal static IEnumerable<Reading>? HollowPlatform(Space space, Subject map, Other? against, int broken) => Platformed(space, platform =>
        (platform.Hollow, $"{Wording.Count(platform.Hollow.Count, "block")} of air or fluid in the ground over its plate"));

    internal static IEnumerable<Reading>? Rim(Space space, Subject map, Other? against, int broken) =>
        space is not { World: { } world, Layout.Enclosures: { } enclosures } ? null
        : enclosures.Where(enclosure => enclosure.Whole).Select(enclosure =>
        {
            var (bare, open) = EnclosureRims.Missing(world, enclosure);
            return new Reading(Value: bare.Count + open.Count, Where: Ordered(bare.Concat(open)), Subject: Subject.Region(enclosure.Id),
                Says: $"{Wording.Count(bare.Count, "block")} of its ring and roof slab without bedrock and {Wording.Count(open.Count, "block")} of its fill open"
                    + $" between y {enclosure.Hall.Lowest} and y {enclosure.Hall.Highest + 1}");
        });

    private static IEnumerable<Reading>? Platformed(Space space, Func<Platform, (IReadOnlyList<BlockRead> Found, string Says)> read) =>
        space is not { World: not null, Standing.Intent: { } intent } ? null
        :
        [
            .. from goal in intent.Destroyables ?? []
               let platform = Platforms.Of(space, goal)
               where platform is not null
               let found = read(platform)
               select new Reading(Value: found.Found.Count, Where: Ordered(found.Found), Subject: Subject.Region(goal.GoalName), Says: found.Says),
        ];

    private static IReadOnlyList<BlockPlace> Ordered(IEnumerable<BlockRead> blocks) =>
        [.. blocks.Select(block => block.At).OrderBy(at => at.Column).ThenBy(at => at.Y)];
}
