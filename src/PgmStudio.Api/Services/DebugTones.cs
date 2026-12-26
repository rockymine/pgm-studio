using PgmStudio.Build.Builder;
using PgmStudio.Build.Paint;
using PgmStudio.Build.Render;
using PgmStudio.Geom;
using PgmStudio.Measures;
using PgmStudio.Render.Debug;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Render.Colour;
using PgmStudio.Render.Image;

namespace PgmStudio.Api.Services;

/// <summary>Columns of a built world that share a name and a colour in a debug picture.</summary>
public sealed record DebugTone(string Label, string Color, IReadOnlyCollection<Column> Columns);

/// <summary>The ways a debug board colours a built world by the piece seen from above in each column.</summary>
public static class DebugTones
{
    /// <summary>By family of pieces: all ground one colour, all trees another.</summary>
    public const string Family = "family";

    /// <summary>By piece, the images of one piece alike.</summary>
    public const string Piece = "piece";

    /// <summary>By the stage of the build that laid it.</summary>
    public const string Stage = "stage";

    public static readonly string[] ByOwner = [Family, Piece, Stage];

    private const string GroundColor = "#8f9a6a", GamePieceColor = "#d6453d", FluidColor = "#3a7bd5";
    private const string RestColor = "#5f636e";

    private static readonly Dictionary<string, (string Label, string Color)> Families = new()
    {
        [PieceKinds.Path] = ("path", "#a8713f"),
        [PieceKinds.Flora] = ("flora", "#5fbf4a"),
        [PieceKinds.Tree] = ("tree", "#1f6b35"),
        [PieceKinds.Boulder] = ("boulder", "#8d8f98"),
        [PieceKinds.House] = ("house", "#e07b2d"),
        [PieceKinds.Fluid] = ("fluid", FluidColor),
        [PieceKinds.WaterLane] = ("fluid", FluidColor),
        [PieceKinds.Object] = ("object", "#e3c22f"),
        [PieceKinds.Cloud] = ("cloud", "#dfe7f2"),
        [PieceKinds.Snow] = ("snow", "#f4f8ff"),
        [PieceKinds.Enclosure] = ("enclosure", "#6d5a8c"),
        [PieceKinds.Paint] = ("ground", GroundColor),
    };

    private static readonly Dictionary<string, string> Stages = new()
    {
        [BuildStages.Ground] = GroundColor,
        [BuildStages.GamePieces] = GamePieceColor,
        [BuildStages.Paint] = "#c9a24a",
        [BuildStages.Caves] = "#4b4f5a",
        [BuildStages.Fluids] = FluidColor,
        [BuildStages.Populate] = "#8a5fc7",
    };

    /// <summary>The columns of a world by what the build record says is on top of each, largest group first.</summary>
    public static IReadOnlyList<DebugTone> Of(BuiltWorld built, string by)
    {
        var record = built.Provenance;
        var groups = new Dictionary<(string Label, string Color), HashSet<Column>>();
        foreach (var (x, z) in record.Every.Select(entry => entry.Cell).Concat(built.Surface.Keys).Distinct())
        {
            var name = record.TopAt(x, z, held => held.Piece.Kind != PieceKinds.Marker) is not { } top ? ("not recorded", "#ff00ff") : by switch
            {
                Piece => ($"{Words(top.Piece.Kind)} {top.Piece.Unit}".TrimEnd(), Hashed($"{top.Piece.Kind}:{top.Piece.Unit}")),
                Stage => StageOf(record.BlockAt(x, top.Courses.Highest, z)?.Laid.Stage ?? BuildStages.Ground),
                _ => FamilyOf(top.Piece, record.WordOf(top.Piece)),
            };
            if (!groups.TryGetValue(name, out var columns)) groups[name] = columns = [];
            columns.Add((x, z));
        }
        return Ordered(groups);
    }

    private static IReadOnlyList<DebugTone> Ordered(Dictionary<(string Label, string Color), HashSet<Column>> groups) =>
        [.. groups.Select(group => new DebugTone(group.Key.Label, group.Key.Color, group.Value))
            .OrderByDescending(tone => tone.Columns.Count).ThenBy(tone => tone.Label, StringComparer.Ordinal)];

    private static (string Label, string Color) FamilyOf(PieceId piece, string word) =>
        piece.OfTheGround ? ("ground", GroundColor)
        : Families.TryGetValue(word, out var family) ? family
        : ("game piece", GamePieceColor);

    private const string LaidColor = "#3c7ec8", PaintedColor = "#c8a32e", RemovedColor = "#c8603c";

    /// <summary>The name and colour of what a step did to blocks, a <see cref="StepBlocks"/> word.</summary>
    public static (string Label, string Color) DidOf(string did) =>
        (did, did switch { StepBlocks.Laid => LaidColor, StepBlocks.Painted => PaintedColor, _ => RemovedColor });

    /// <summary>The name and colour of a kind of piece, a family's colour where it has one.</summary>
    public static (string Label, string Color) KindOf(string kind) =>
        (Words(kind), GroundKinds.TryGetValue(kind, out var ground) ? ground
            : Families.TryGetValue(kind, out var family) ? family.Color : Hashed(kind));

    private static readonly Dictionary<string, string> GroundKinds = new()
    {
        [PieceKinds.Shape] = "#c9b458",
        [PieceKinds.Modifier] = "#8e5cc2",
        [PieceKinds.Fix] = "#e0518c",
        [PieceKinds.Carve] = RemovedColor,
        [PieceKinds.CaveDressing] = "#7a5236",
    };

    /// <summary>The name and colour of one piece with its images, as <see cref="Piece"/> colours it.</summary>
    public static (string Label, string Color) PieceOf(PieceId piece) =>
        ($"{piece.Kind}:{piece.Unit}".TrimEnd(':'), Hashed($"{piece.Kind}:{piece.Unit}"));

    /// <summary>The name and colour of a stage of the build.</summary>
    public static (string Label, string Color) StageOf(string stage) => (stage, Stages.GetValueOrDefault(stage, GroundColor));

    private static string Words(string kind) =>
        string.Concat(kind.Select(letter => char.IsUpper(letter) ? $" {char.ToLowerInvariant(letter)}" : $"{letter}"));

    /// <summary>A colour that is the same for the same name.</summary>
    public static string Hashed(string name)
    {
        var hash = 2166136261u;
        foreach (var letter in name) hash = (hash ^ letter) * 16777619u;
        hash ^= hash >> 15;
        double hue = hash % 997 / 997.0 * 6, strength = 0.35 + 0.4 * ((hash >> 10) % 97 / 97.0), light = 0.6 + 0.35 * ((hash >> 18) % 89 / 89.0);
        int Channel(double turn)
        {
            var away = Math.Clamp(Math.Abs((hue + turn) % 6 - 3) - 1, 0, 1);
            return (int)(255 * light * (1 - strength * (1 - away)));
        }
        return $"#{Channel(0):x2}{Channel(4):x2}{Channel(2):x2}";
    }

    /// <summary>The colour of each column's topmost block, trees and roofs included, in its biome.</summary>
    public static Dictionary<Column, int> TopBlocks(BuiltWorld built)
    {
        var tones = new Dictionary<Column, int>();
        foreach (var ((x, z), top) in WorldColumns.Tops(built.World)) tones[(x, z)] = BlockColor(built, x, top, z);
        return tones;
    }

    /// <summary>The colour of a block as the biome of its column tints it.</summary>
    public static int BlockColor(BuiltWorld built, int x, int y, int z)
    {
        var block = BlockRead.Of(built.World, x, y, z);
        return BiomeColours.PackedRgb(block.Id, block.Data, built.World.GetBiome(x, z), x, z);
    }

    /// <summary>Paints the tones on a board, every tone outside <paramref name="only"/> in one grey.</summary>
    public static void Paint(DebugBoard board, IReadOnlyList<DebugTone> tones, IReadOnlySet<string>? only = null)
    {
        if (only is not null)
            board.Painted(tones.Where(tone => !only.Contains(tone.Label)).SelectMany(tone => tone.Columns), "everything else", RestColor);
        foreach (var tone in tones)
            if (only is null || only.Contains(tone.Label)) board.Painted(tone.Columns, tone.Label, tone.Color);
    }

    /// <summary>By the ground's paint family, its angle, how a player gets to it, and whether it matches its images.</summary>
    public const string Ground = "paint", Angle = "angle", Reach = "reach", Mirror = "mirror";

    public static readonly string[] ByGround = [Ground, Angle, Reach, Mirror];

    private const int LevelColor = 0x3f8f5b, SteepColor = 0xd8432f;

    /// <summary>The ground in bands of ten degrees from level, the angle a slope band of the paint is picked by.</summary>
    public static IReadOnlyList<DebugTone> Angled(IReadOnlyDictionary<Column, int> surface) =>
        [.. surface.Keys.GroupBy(cell => SurfaceGradient.Degrees(surface, cell.X, cell.Z) / 10).OrderBy(band => band.Key)
            .Select(band => new DebugTone($"{band.Key * 10} to {band.Key * 10 + 9} degrees",
                $"#{Raster.Lerp(LevelColor, SteepColor, band.Key / 8.0):x6}", [.. band]))];

    private const string StructureColor = "#2a2d33", DeepColor = "#1b3a5c", PartialColor = "#c08030", BridgedColor = "#38bdf8";
    private const string MatchingColor = "#8e9199", UnlikeColor = "#e0483c", RepaintedColor = "#e8a33d";

    /// <summary>The ground by paint family, with what is built on it, flooded or outside every family apart.</summary>
    public static IReadOnlyList<DebugTone> Painted(BuiltWorld built) =>
        [.. SurfaceReport.Parts(built.World).GroupBy(entry => entry.Value)
            .Select(group => new DebugTone(group.Key, group.Key switch
            {
                SurfaceReport.Structure => StructureColor,
                SurfaceReport.UnderFluid => DeepColor,
                SurfaceReport.PartialBlock => PartialColor,
                _ => $"#{TerrainPalette.ColourOf(group.Key):x6}",
            }, [.. group.Select(entry => entry.Key)]))
            .OrderByDescending(tone => tone.Columns.Count).ThenBy(tone => tone.Label, StringComparer.Ordinal)];

    /// <summary>The ground by the easiest way a player gets to each column, and the void a build zone opens.</summary>
    public static IReadOnlyList<DebugTone> Reached(GroundReach.Result read) =>
        Held(new("on foot", "#3fae72", [.. read.Columns.Where(column => column.Value == 0).Select(column => column.Key)]),
            new("with blocks", "#e8c54e", [.. read.Columns.Where(column => column.Value > 0).Select(column => column.Key)]),
            new("not at all", "#b0803a", [.. read.Columns.Where(column => column.Value is null).Select(column => column.Key)]),
            new("no room to stand", RestColor, read.NoRoom), new("void players may bridge", BridgedColor, read.Bridged));

    /// <summary>The columns by whether they match every image the symmetry gives them.</summary>
    public static IReadOnlyList<DebugTone> Matched(MirrorReport.Result read) =>
        Held(new("matches its images", MatchingColor, read.PairedColumns), new("another shape", UnlikeColor, read.UnpairedColumns),
            new("same shape, other blocks", RepaintedColor, read.RepaintedColumns));

    private static IReadOnlyList<DebugTone> Held(params DebugTone[] tones) => [.. tones.Where(tone => tone.Columns.Count > 0)];

    /// <summary>What walking to a column costs, by the measurement the columns are coloured by.</summary>
    public static readonly string[] ByWalk = ["placed", "distance", "falls"];

    private const int WalkBands = 8;
    private const int NearColor = 0x2f6d4f, FarColor = 0xe8c54e;

    /// <summary>The ground of a walk in equal bands of what reaching it costs, nearest first.</summary>
    public static IReadOnlyList<DebugTone> Walked(WalkGround ground, IReadOnlyDictionary<WalkPlace, WalkCost> field, string by)
    {
        int Read(WalkCost cost) => by switch { "distance" => cost.Distance, "falls" => cost.Falls, _ => cost.Blocks };
        var unit = by switch { "distance" => "blocks away", "falls" => "blocks fallen", _ => "blocks placed" };
        var cheapest = field.GroupBy(entry => entry.Key.Cell).ToDictionary(group => group.Key, group => group.Min(entry => Read(entry.Value)));

        var tones = new List<DebugTone>();
        if (cheapest.Count > 0)
        {
            var wide = Math.Max(1, (cheapest.Values.Max() + WalkBands) / WalkBands);
            foreach (var band in cheapest.GroupBy(entry => entry.Value / wide).OrderBy(band => band.Key))
                tones.Add(new DebugTone(wide == 1 ? $"{band.Key} {unit}" : $"{band.Key * wide} to {(band.Key + 1) * wide - 1} {unit}",
                    $"#{Raster.Lerp(NearColor, FarColor, band.Key / (WalkBands - 1.0)):x6}", [.. band.Select(entry => entry.Key)]));
        }
        var unreached = ground.Footprint.Where(cell => !cheapest.ContainsKey(cell)).ToList();
        if (unreached.Count > 0) tones.Add(new DebugTone("never reached", "#3a4149", unreached));
        return tones;
    }
}
