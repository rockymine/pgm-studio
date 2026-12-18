using PgmStudio.Minecraft.Movement;
using PgmStudio.Api.Endpoints;
using PgmStudio.Analysis.Playability;
using PgmStudio.Analysis.Scan;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Geom.Render;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Render;
using PgmStudio.Pgm.Sketch;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Api.Services;

/// <summary>
/// A built world as a <see cref="DebugBoard"/>: the terrain's top of every column as height, the columns with
/// a block over a player's head as roofed, and the map's spawns, goals, wool rooms and apply regions as
/// regions over it. Every box comes from <see cref="TopDownRender.Overlays"/>, which reads a region through
/// <c>RegionBoxes</c>, so no coordinate here is converted by hand.
/// </summary>
internal static class DebugBoards
{
    public static DebugBoard Of(BuiltRead read, bool blocks = false)
    {
        var surface = read.Built.Surface;
        var board = new DebugBoard
        {
            Heights = surface,
            Tones = blocks ? TopBlockTones(read.Built) : null,
            Covered = CoveredColumns(read),
            Title = read.Name,
        };

        if (read.Map is null) return board;
        foreach (var overlay in TopDownRender.Overlays(read.Map))
        {
            var kind = overlay.Label.Split(' ')[0];
            var color = kind == "apply" ? DebugColors.BuildZone : $"#{overlay.PackedRgb:x6}";
            var label = kind switch { "apply" => "region", "core" => "core", _ => overlay.Label };
            board.Region(overlay.Box.Footprint, label, color, filled: overlay.Filled, kind: kind == "apply" ? "region" : kind);
        }

        return board;
    }

    private static Dictionary<(int X, int Z), int> TopBlockTones(BuiltWorld built)
    {
        var tones = new Dictionary<(int X, int Z), int>();
        foreach (var ((x, z), top) in built.Surface)
        {
            var y = top;
            while (y > 0 && built.World.GetBlock(x, y, z).Id == 0) y--;
            var (id, data) = built.World.GetBlock(x, y, z);
            tones[(x, z)] = BlockPalette.PackedRgbIn(id, data, built.World.GetBiome(x, z), x, z);
        }
        return tones;
    }

    /// <summary>An upright cut through the built world, each block coloured by its owner in the build record, or by itself.</summary>
    public static DebugBoard Cut(BuiltRead read, DebugPlane plane, int at, (int X, int Y, int Z)? thing, bool blocks,
        ref ColumnRect? crop)
    {
        var world = read.Built.World;
        var record = read.Built.Provenance;
        (int X, int Z) Place(int across) => plane == DebugPlane.CutAlongX ? (across, at) : (at, across);
        var owner = thing is { } named ? record.ClaimAt(named.X, named.Y, named.Z)?.Owner : null;

        if (crop is null)
        {
            if (thing is { } centre)
            {
                var across = plane == DebugPlane.CutAlongX ? centre.X : centre.Z;
                crop = new ColumnRect(across - 10, centre.Y - 10, across + 11, centre.Y + 9);
            }
            else
            {
                var line = read.Built.Surface
                    .Where(entry => (plane == DebugPlane.CutAlongX ? entry.Key.Z : entry.Key.X) == at)
                    .Select(entry => (Across: plane == DebugPlane.CutAlongX ? entry.Key.X : entry.Key.Z, Top: entry.Value))
                    .ToList();
                crop = line.Count == 0
                    ? new ColumnRect(-16, 48, 17, 97)
                    : new ColumnRect(line.Min(entry => entry.Across), line.Min(entry => entry.Top) - 6,
                        line.Max(entry => entry.Across) + 1, line.Max(entry => entry.Top) + 13);
            }
        }

        var classes = CutClasses.ToDictionary(entry => entry.Label, _ => new List<(int X, int Z)>());
        var tones = blocks ? new Dictionary<(int X, int Z), int>() : null;
        var owned = new List<Column>();
        var frame = crop.Value;
        for (var across = frame.MinX; across < frame.MaxX; across++)
            for (var y = Math.Max(frame.MinZ, 0); y < Math.Min(frame.MaxZ, VoxelWorld.MaxHeight); y++)
            {
                var (x, z) = Place(across);
                var (id, data) = world.GetBlock(x, y, z);
                if (id == 0) continue;
                var claim = record.ClaimAt(x, y, z);
                var label = owner is not null && claim?.Owner == owner ? TheThing
                    : BlockRoles.IsLiquid(id) ? "fluid"
                    : claim is null ? "unowned block"
                    : claim.Value.OfTheGround ? "ground"
                    : "another thing";
                if (label == TheThing) owned.Add(new Column(across, y));
                if (tones is not null) tones[(across, y)] = BlockPalette.PackedRgb(id, data);
                else classes[label].Add((across, y));
            }

        var title = plane == DebugPlane.CutAlongX ? $"{read.Name}, cut at z {at}" : $"{read.Name}, cut at x {at}";
        var board = new DebugBoard { Plane = plane, Tones = tones, Title = title };
        foreach (var (label, color) in CutClasses)
            if (classes[label].Count > 0) board.Columns(classes[label], label, color, 1);
        if (tones is not null && owned.Count > 0)
        {
            var inside = owned.ToHashSet();
            board.Edges(BlockEdge.Leaving(owned, inside.Contains), TheThing, CutClasses[0].Color);
        }
        return board;
    }

    private const string TheThing = "the thing";

    private static readonly (string Label, string Color)[] CutClasses =
    [
        (TheThing, "#d93636"), ("ground", "#c4a57a"), ("another thing", "#3465a4"),
        ("fluid", "#74b9ff"), ("unowned block", "#8a8a8a"),
    ];

    private static HashSet<(int X, int Z)> CoveredColumns(BuiltRead read)
    {
        var covered = new HashSet<(int X, int Z)>();
        if (read.Doc is { } doc && MapWalk.Built(read.Built, doc) is { Eyes: { } eyes } walk)
        {
            var ground = GoalSight.UnderSky(walk.Ground, eyes.Cover);
            if (ground.Clear is { } clear)
                foreach (var place in clear.Keys) covered.Add((place.X, place.Z));

            // A goal's own blocks roof the ground under them, and no check reads that as a roof.
            foreach (var goal in eyes.Goals)
                covered.ExceptWith(Cells(goal.Box.Footprint));
            return covered;
        }

        var surface = read.Built.Surface;
        foreach (var (x, z, runs) in WorldColumns.Of(read.Built.World))
            if (surface.TryGetValue((x, z), out var top) && runs.Any(run => run.YBottom >= top + 2))
                covered.Add((x, z));
        return covered;
    }

    private static IEnumerable<(int X, int Z)> Cells(ColumnRect rect)
    {
        for (var x = rect.MinX; x < rect.MaxX; x++)
            for (var z = rect.MinZ; z < rect.MaxZ; z++)
                yield return (x, z);
    }

    /// <summary>Draws the walk between two stated places as a route with its length in blocks; nothing where
    /// either end is not stated or no walk joins them. Roofed stretches are the columns the board marks
    /// covered.</summary>
    public static void AddWalk(DebugBoard board, BuiltRead read, string? from, string? to, string? team)
    {
        if (from is null || to is null) return;
        var shared = WalkReads.Ground(read);
        var ground = WorldWalk.For(shared, read.Doc, WalkReads.Team(team, read));
        if (WalkReads.Seat(from, shared) is not { } start || WalkReads.Seat(to, shared) is not { } end) return;
        if (Walk.Between(start, end, ground, WalkAim.Reach) is not { } path) return;

        var blocks = path.Cells.ToList();
        board.Path(blocks, $"walk, {path.Cost.Distance} blocks", DebugColors.Attack, roofed: [.. blocks.Select(cell => board.Covered.Contains(cell))]);
        board.Mark(start.X, start.Z, "from", DebugColors.Spawn);
        board.Mark(end.X, end.Z, "to", DebugColors.Monument, DebugMarkShape.Square);
    }

    /// <summary>Outlines every shape of the sketch the world is built from, each symmetry copy apart and tagged
    /// with its id. Ground a shape adds is outlined solid and ground it takes away dashed.</summary>
    public static void AddShapes(DebugBoard board, string layoutJson)
    {
        foreach (var (_, shape, operation, columns) in SketchRasterizer.ShapeOutlines(SketchLayout.Parse(layoutJson)))
        {
            var takes = operation == Vocabulary.ShapeOperations.Subtract;
            board.Outline(columns, takes ? "shape taking ground away" : "shape edge", takes ? ShapeCut : ShapeEdge,
                dashed: takes, tag: shape);
        }
    }

    private const string ShapeEdge = "#ff6f00", ShapeCut = "#00acc1";

    public static readonly string[] Measures = ["sight", "roof", "grade", "breadth", "crowded"];

    /// <summary>Draws the way each spawn walks to each goal, one segment per station of the way, coloured by one
    /// measurement of that station, and outlines each goal. The stations are the ones the goal checks read, so a
    /// colour here is the number a complaint was raised on.</summary>
    public static void AddSteps(DebugBoard board, BuiltRead read, string measure)
    {
        if (read.Doc is not { } doc) return;
        var walk = MapWalk.Built(read.Built, doc);
        if (walk.Eyes is not { } eyes) return;
        var spawns = NavPoints.Of(doc, (walk.Ground.Bounds.X, walk.Ground.Bounds.Z, walk.Ground.Bounds.MaxX,
            walk.Ground.Bounds.MaxZ)).Where(point => point.Kind == "spawn").ToList();
        var ground = GoalSight.UnderSky(walk.Ground, eyes.Cover);

        foreach (var goal in eyes.Goals.Concat(eyes.Rooms))
        {
            var goalRead = GoalSight.Read(goal, ground, eyes.StopsSight, eyes.Stands, spawns, GoalSight.Judged);
            var box = goal.Box.Footprint;
            board.Region(box, "", DebugColors.Monument, filled: false, kind: goal.Kind);
            foreach (var journey in goalRead.Journeys)
            {
                var stations = journey.Stations;
                if (stations.Count < 2) continue;
                var colors = stations.Select(station => Color(measure, station)).ToList();
                var roofed = stations.Select(station => station.Roofed).ToList();
                board.Path([.. stations.Select(station => (station.Place.X, station.Place.Z))],
                    "", DebugColors.Attack, roofed: roofed, segmentColors: colors);
            }
        }

        foreach (var (color, text) in Key(measure)) board.Key(color, text);
    }

    private const string Good = "#2e9d4a", Bad = "#e53935", Warn = "#f0a000", Quiet = "#777777", Roof = "#7b2fa8";

    private static string Color(string measure, JourneyStation station) => measure switch
    {
        "sight" => station.SeenAhead ? Good : Bad,
        "roof" => station.Roofed ? Roof : Quiet,
        "grade" => Math.Abs(station.Grade) >= 35 ? Bad : Math.Abs(station.Grade) >= 20 ? Warn : Good,
        "breadth" => station.Breadth < 3 ? Bad : station.Breadth < 5 ? Warn : Good,
        _ => station.Crowded >= 0.5 ? Bad : station.Crowded >= 0.25 ? Warn : Good,
    };

    private static (string Color, string Text)[] Key(string measure) => measure switch
    {
        "sight" => [(Good, "goal in sight ahead"), (Bad, "goal not in sight")],
        "roof" => [(Roof, "under a roof"), (Quiet, "open sky")],
        "grade" => [(Good, "under 20 degrees"), (Warn, "20 to 34 degrees"), (Bad, "35 degrees or more")],
        "breadth" => [(Good, "5 blocks or more across"), (Warn, "3 or 4 across"), (Bad, "under 3 across")],
        _ => [(Good, "under a quarter blocked"), (Warn, "a quarter to a half blocked"), (Bad, "half or more blocked")],
    };
}
