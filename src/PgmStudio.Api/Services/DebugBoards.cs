using PgmStudio.Intent;
using PgmStudio.Build.Builder;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Api.Endpoints;
using PgmStudio.Analysis.Playability;
using PgmStudio.Analysis.Scan;
using PgmStudio.Export;
using PgmStudio.Geom;
using PgmStudio.Render.Debug;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Render;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Sketch;
using PgmStudio.Render.Image;

namespace PgmStudio.Api.Services;

/// <summary>A built world as a <see cref="DebugBoard"/>: its heights, its roofed columns, and the regions the map declares.</summary>
internal static class DebugBoards
{
    /// <summary>The farthest behind a cut a block is still drawn.</summary>
    public const int MostDepth = 16;

    /// <summary>The board from above, its ground coloured by a tone and its roofs hatched where asked.</summary>
    public static DebugBoard Of(BuiltRead read, string? tone = null, bool roofs = true)
    {
        var surface = read.Built.Surface;
        var board = new DebugBoard
        {
            Heights = surface,
            Tones = tone switch
            {
                "blocks" => TopBlockTones(read.Built),
                "top" => DebugTones.TopBlocks(read.Built),
                _ => null,
            },
            Covered = roofs ? CoveredColumns(read) : new HashSet<(int X, int Z)>(),
            Title = read.Name,
        };

        if (read.Map is null) return board;
        foreach (var overlay in DeclaredBoxes.Overlays(read.Map))
        {
            var isRule = overlay.Kind == DeclaredBoxes.Rule;
            board.Region(overlay.Blocks, overlay.Label, isRule ? DebugColors.BuildZone : $"#{overlay.PackedRgb:x6}",
                filled: !isRule, kind: overlay.Kind);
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
            tones[(x, z)] = DebugTones.BlockColor(built, x, y, z);
        }
        return tones;
    }

    /// <summary>An upright cut, an empty place showing the nearest block up to <paramref name="depth"/> behind it.</summary>
    public static DebugBoard Cut(BuiltRead read, DebugPlane plane, int at, (int X, int Y, int Z)? thing, bool blocks,
        int depth, ref ColumnRect? crop)
    {
        var world = read.Built.World;
        var record = read.Built.Provenance;
        depth = Math.Min(depth, MostDepth);
        (int X, int Z) Place(int across, int behind = 0) => plane == DebugPlane.CutAlongX ? (across, at + behind) : (at + behind, across);
        var owner = thing is { } named ? record.BlockAt(named.X, named.Y, named.Z)?.Piece : null;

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
                if (id == 0)
                {
                    for (var behind = 1; behind <= depth; behind++)
                    {
                        var (farX, farZ) = Place(across, behind);
                        if (world.GetBlock(farX, y, farZ).Id == 0) continue;
                        if (tones is null) classes[Behind].Add((across, y));
                        else tones[(across, y)] = Raster.Scale(DebugTones.BlockColor(read.Built, farX, y, farZ), 0.75 - 0.3 * behind / depth);
                        break;
                    }
                    continue;
                }
                var piece = record.BlockAt(x, y, z)?.Piece;
                var label = owner is not null && piece == owner ? TheThing
                    : Blocks.Is(id, BlockTag.Liquid) ? "fluid"
                    : piece is null ? "unowned block"
                    : piece.Value.OfTheGround ? "ground"
                    : "another thing";
                if (label == TheThing) owned.Add(new Column(across, y));
                if (tones is not null) tones[(across, y)] = DebugTones.BlockColor(read.Built, x, y, z);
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

    private const string TheThing = "the thing", Behind = "behind the cut";

    private static readonly (string Label, string Color)[] CutClasses =
    [
        (TheThing, "#d93636"), ("ground", "#c4a57a"), ("another thing", "#3465a4"),
        ("fluid", "#74b9ff"), ("unowned block", "#8a8a8a"), (Behind, "#c9ced8"),
    ];

    private static HashSet<(int X, int Z)> CoveredColumns(BuiltRead read)
    {
        var covered = new HashSet<(int X, int Z)>();
        if (read.Doc is { } doc && MapWalk.Built(read.Built, doc) is { Eyes: { } eyes } walk)
        {
            var ground = walk.Ground.Uncovered(eyes.Cover);
            if (ground.Clear is { } clear)
                foreach (var place in clear.Keys) covered.Add((place.X, place.Z));

            // A goal's own blocks roof the ground under them, and no check reads that as a roof.
            foreach (var goal in eyes.Goals)
                covered.ExceptWith(goal.Box.Footprint.Cells().Select(cell => ((int X, int Z))cell));
            return covered;
        }

        var surface = read.Built.Surface;
        foreach (var (x, z, runs) in WorldColumns.Of(read.Built.World))
            if (surface.TryGetValue((x, z), out var top) && runs.Any(run => run.YBottom >= top + 2))
                covered.Add((x, z));
        return covered;
    }

    private static readonly string[] WalkColors = [DebugColors.Attack, DebugColors.Defence, DebugColors.Wool, DebugColors.Room];

    /// <summary>Colours the ground artefacts of the named kinds, a colour for each kind.</summary>
    public static void AddArtefacts(DebugBoard board, BuiltRead read, IReadOnlyCollection<string> kinds)
    {
        var found = GroundArtefactRead.Of(read.Built.Surface, read.Built.Provenance, read.Built.World).Found.ToLookup(laid => laid.Kind);
        foreach (var (kind, color) in kinds.Distinct().Where(found.Contains).Zip(ArtefactColors))
            board.Columns([.. found[kind].SelectMany(laid => laid.Artefact.Cells).Distinct()], kind, color, 0.85);
    }

    private static readonly string[] ArtefactColors =
        ["#ff1744", "#ff9100", "#ffea00", "#00e5ff", "#d500f9", "#2979ff", "#76ff03", "#ff80ab", "#a1887f", "#ffffff", "#1de9b6", "#c6ff00", "#b388ff"];

    /// <summary>Draws the walk of every named aim between two stated places, each labelled with its length in blocks.</summary>
    public static void AddWalk(DebugBoard board, BuiltRead read, string? from, string? to, string? team, IReadOnlyList<string> aims)
    {
        if (from is null || to is null) return;
        var shared = WalkReads.Ground(read);
        var ground = WorldWalk.For(shared, read.Doc, WalkReads.Team(team, read));
        if (WalkReads.Seat(from, shared) is not { } start || WalkReads.Seat(to, shared) is not { } end) return;
        foreach (var (asked, color) in (aims.Count > 0 ? aims.Distinct() : [WalkReads.Aims[0]]).Zip(WalkColors))
        {
            if (Walk.Between(start, end, ground, WalkReads.Aim(asked)) is not { } path) continue;
            var blocks = path.Cells.ToList();
            board.Path(blocks, $"{(aims.Count > 1 ? $"{asked} " : "")}walk, {path.Cost.Distance} blocks", color,
                roofed: [.. blocks.Select(cell => board.Covered.Contains(cell))]);
        }
        board.Mark(start.X, start.Z, "from", DebugColors.Spawn);
        board.Mark(end.X, end.Z, "to", DebugColors.Monument, DebugMarkShape.Square);
    }

    /// <summary>Which ground joins up, or null where the world has none.</summary>
    public static GroundReach.Result? Reached(BuiltRead read)
    {
        var (chunks, bridgeable) = WorldReads.Reach(read);
        return GroundReach.Read(chunks, DeclaredBoxes.Markers(read.Map), bridgeable, read.Map?.MaxBuildHeight);
    }

    /// <summary>Marks every spawn and goal that stands apart from the largest stretch of ground.</summary>
    public static void AddCutOff(DebugBoard board, GroundReach.Result? read)
    {
        foreach (var marker in read?.CutOff ?? [])
            board.Region(marker.Box.Footprint, "", Bad, filled: false, kind: "cut off from the joined ground");
    }

    /// <summary>The symmetry a board is compared by: the one asked for, or the one it was laid to.</summary>
    public static Fold Compared(BuiltRead read, string? mode)
    {
        var laidTo = read.Built.Intent.Symmetry ?? Fold.None;
        return mode is { Length: > 0 } asked ? laidTo with { Mode = FoldModes.Asked(asked) } : laidTo;
    }

    /// <summary>Marks the point a board turns about or the middle its halves mirror across.</summary>
    public static void AddCentre(DebugBoard board, Fold fold) =>
        board.Mark((int)Math.Floor(fold.CenterX), (int)Math.Floor(fold.CenterZ), "centre", "#4fc3f7", DebugMarkShape.Ring);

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

    /// <summary>Outlines and tints each region of the board reading called one of <paramref name="words"/>, tagged with its number and team.</summary>
    public static void AddRegions(DebugBoard board, string layoutJson, MapIntent intent, IReadOnlyCollection<string> words)
    {
        foreach (var region in BoardReading.Of(layoutJson, intent) ?? [])
        {
            if (!words.Contains(region.Word)) continue;
            var color = RegionColors[region.Word];
            if (region.Word != Vocabulary.BoardRegions.Island) board.Columns(region.Columns.Select(column => (column.X, column.Z)), region.Word, color, 0.4);
            board.Outline(region.Columns, region.Word, color, tag: region.Team is { } team ? $"{region.Number} {team}" : $"{region.Number}");
        }
    }

    private static readonly Dictionary<string, string> RegionColors = new()
    {
        [Vocabulary.BoardRegions.Island] = "#37474f",
        [Vocabulary.BoardRegions.SteppingStone] = "#8e44ad",
        [Vocabulary.BoardRegions.FrontLine] = "#e53935",
        [Vocabulary.BoardRegions.Crossing] = "#ff9800",
        [Vocabulary.BoardRegions.Lane] = "#2fa84f",
        [Vocabulary.BoardRegions.IsolationCut] = "#e0409a",
        [Vocabulary.BoardRegions.Hole] = "#111111",
        [Vocabulary.BoardRegions.MiddleZone] = "#1e88e5",
    };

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
        var spawns = NavPoints.Of(doc, (walk.Ground.Bounds.MinX, walk.Ground.Bounds.MinZ, walk.Ground.Bounds.MaxX,
            walk.Ground.Bounds.MaxZ)).Where(point => point.Kind == "spawn").ToList();
        var ground = walk.Ground.Uncovered(eyes.Cover);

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
