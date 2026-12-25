using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;

namespace PgmStudio.Build.Reading;

/// <summary>
/// The ground a sketched board's structure is read off, one block to a cell: every column the layout builds,
/// owned by the group whose shape forms it, and every spawn and wool region, owned by the room it holds. A
/// cell's team is the image of the mirrored group that drew it, or where its group does not mirror, the image of
/// the spawn nearest it;
/// building is allowed where the intent states a build area, and each wool's room is its region at every
/// image. <see cref="BoardDeriver.Derive(BoardGround)"/> reads it as it reads a plan's.
/// </summary>
public static class SketchGround
{
    /// <summary>The ground the layout and the intent's play pieces make, <paramref name="cell"/> blocks to a cell;
    /// null where the layout builds nothing. A cell of several blocks stands where more than half its blocks do,
    /// owned by the owner and the team most of them carry, and is buildable where more than half of them are.</summary>
    public static BoardGround? Of(string layoutJson, MapIntent intent, int cell)
    {
        var blocks = Of(layoutJson, intent);
        if (blocks is null || cell <= 1) return blocks;
        var half = cell * cell / 2;
        Column Coarse(Column block) => Column.CellHolding(block.X, block.Z, cell);

        var filled = new Dictionary<Column, (string Owner, int K)>();
        foreach (var group in blocks.Filled.GroupBy(entry => Coarse(entry.Key)).Where(group => group.Count() > half))
            filled[group.Key] = (Most(group.Select(entry => entry.Value.Owner)), Most(group.Select(entry => entry.Value.K)));
        var build = blocks.Build.GroupBy(Coarse).Where(group => group.Count() > half).Select(group => group.Key).ToHashSet();
        var rooms = blocks.WoolRooms
            .Select(room => room with
            {
                Cells = room.Cells.Select(Coarse).ToHashSet(),
                Walls = (room.Walls ?? new HashSet<Column>()).GroupBy(Coarse).Where(group => group.Count() > half).Select(group => group.Key).ToHashSet(),
            })
            .ToList();
        return new BoardGround(cell, filled, build, blocks.SpawnOwners, blocks.WoolOwners, rooms);
    }

    private static T Most<T>(IEnumerable<T> values) where T : notnull =>
        values.GroupBy(value => value).OrderByDescending(group => group.Count()).First().Key;

    /// <summary>The ground the layout and the intent's play pieces make, one block to a cell; null where the
    /// layout builds nothing.</summary>
    public static BoardGround? Of(string layoutJson, MapIntent intent)
    {
        var sketch = SketchImages.Parse(layoutJson);
        var segments = SketchRasterizer.RasterizeColumns(sketch);
        var overhead = Overhead(segments, sketch.Layers.Where(layer => layer.OfPiece).Select(layer => layer.Id!).ToHashSet(StringComparer.Ordinal));
        var footprint = segments.Select(segment => new Column(segment.X, segment.Z)).Distinct().Where(cell => !overhead.Contains(cell)).ToList();
        if (footprint.Count == 0) return null;
        intent = intent.Played();
        var groups = SketchRasterizer.GroupOwners(layoutJson);
        var spawns = intent.Spawns.Where(spawn => spawn.Protection.Count > 0).ToList();
        int TeamOf(Column cell) => TeamTerritory.NearestSpawn(spawns, cell)?.Stamp.Image ?? 0;

        // A mirrored group's copies carry the image that drew them, which is the team the fan gives them; ground
        // drawn by hand on each side, unmirrored, belongs to the team whose spawn is nearest.
        var images = new Dictionary<Column, int>();
        foreach (var ((_, x, z), image) in MirroredImages(sketch)) images[(x, z)] = image;

        var filled = new Dictionary<Column, (string Owner, int K)>();
        foreach (var (x, z) in footprint)
            filled[(x, z)] = (groups.GetValueOrDefault((x, z), GroundOwner),
                images.TryGetValue((x, z), out var image) ? image : TeamOf((x, z)));

        var wools = intent.Wools ?? [];
        foreach (var spawn in spawns)
            foreach (var cell in spawn.Protection.SelectMany(ring => ring.Cells())) filled[cell] = (spawn.Id, spawn.Stamp.Image);
        foreach (var wool in wools)
            foreach (var cell in wool.Protection.SelectMany(ring => ring.Cells())) filled[cell] = (wool.Id, wool.Stamp.Image);

        var build = (intent.Build?.Areas ?? []).SelectMany(area => area.Cells()).ToHashSet();
        var units = wools.Select(wool => wool.Stamp.Unit).Distinct().ToList();
        var enclosures = wools.Count == 0 ? [] : SketchRasterizer.Enclosures(sketch);
        var rooms = wools.Where(wool => wool.Protection.Count > 0)
            .OrderBy(wool => units.IndexOf(wool.Stamp.Unit)).ThenBy(wool => wool.Stamp.Image)
            .Select(wool => new BoardWoolRoom(wool.Protection.SelectMany(ring => ring.Cells()).ToHashSet(), WallsRound(enclosures, wool)))
            .Where(room => room.Cells.Count > 0)
            .ToList();

        // A room's ground is its owner's however the regions overlap, so a spawn sharing ground with a wool is both.
        HashSet<string> OwnersOf(IEnumerable<RegionRing> regions) =>
            regions.SelectMany(ring => ring.Cells()).Where(filled.ContainsKey).Select(cell => filled[cell].Owner).ToHashSet(StringComparer.Ordinal);
        return new BoardGround(1, filled, build,
            OwnersOf(spawns.SelectMany(spawn => spawn.Protection)), OwnersOf(wools.SelectMany(wool => wool.Protection)), rooms);
    }

    /// <summary>The columns holding only a thing in the air that no player walks onto.</summary>
    /// <param name="columns">Every span of the board.</param>
    /// <param name="thingLayers">The layers that draw a slice of a thing.</param>
    public static IReadOnlySet<Column> Overhead(IReadOnlyList<ColumnSegment> columns, IReadOnlySet<string> thingLayers)
    {
        var hung = columns.Select(segment => (Column)(segment.X, segment.Z)).ToHashSet();
        hung.ExceptWith(columns.Where(segment => !thingLayers.Contains(segment.Layer) || segment.YFloor <= 0).Select(segment => (Column)(segment.X, segment.Z)));
        if (hung.Count == 0) return hung;

        var solid = columns.Where(segment => segment.LastY >= segment.YFloor).ToList();
        var loose = Distance.Unheld(ColumnRect.Around(columns.Select(segment => (Column)(segment.X, segment.Z))),
            solid.Select(segment => (segment.X, segment.Z, segment.YFloor, segment.LastY))).SelectMany(group => group.Blocks).ToHashSet();
        var rooted = solid.Where(segment => !thingLayers.Contains(segment.Layer) || !loose.Contains((segment.X, segment.LastY, segment.Z))).ToList();
        hung.ExceptWith(rooted.Select(segment => (Column)(segment.X, segment.Z)));
        if (hung.Count == 0) return hung;

        var places = WalkGround.OfSpans(solid.Select(segment => (segment.X, segment.Z, segment.YFloor, segment.LastY)), []);
        var parts = Walk.Components(places, OnFoot);
        var stood = rooted.Select(segment => new WalkPlace(segment.X, segment.Z, segment.YTop)).ToHashSet();
        var reached = parts.Where(entry => stood.Contains(entry.Key)).Select(entry => entry.Value).ToHashSet();
        hung.ExceptWith(parts.Where(entry => reached.Contains(entry.Value)).Select(entry => entry.Key.Cell));
        return hung;
    }

    private const int OnFoot = 1;

    private static HashSet<Column> WallsRound(IReadOnlyList<Enclosure> enclosures, WoolIntent wool) =>
        enclosures.FirstOrDefault(enclosure => wool.Layer == enclosure.PartsLayer && wool.Protection.Any(ring => ring.Cells().Any(enclosure.Floor.ContainsKey))) is not { } hall ? []
        : [.. hall.Void.Concat(hall.Fill).Concat(hall.Bedrock).Except(hall.Entries.SelectMany(entry => entry.Passage.Keys))];

    /// <summary>The image that drew each cell of a mirroring group, by layer; a cell of no such group is absent.</summary>
    internal static Dictionary<(string Layer, int X, int Z), int> MirroredImages(SketchImages sketch)
    {
        var mirrored = sketch.Layers
            .SelectMany(layer => layer.Groups.Where(group => group.Mirrors).SelectMany(group => group.ShapeIds.Select(id => (layer.Id, id))))
            .ToHashSet();
        var images = new Dictionary<(string Layer, int X, int Z), int>();
        foreach (var (cell, owners) in SketchRasterizer.ShapeScopeOwners(sketch, shape => shape.Role is null))
            if (mirrored.Contains((cell.Layer, owners[0].Shape))) images[cell] = owners[0].Image;
        return images;
    }

    /// <summary>Who a column standing in no group is owned by.</summary>
    public const string GroundOwner = "ground";
}
