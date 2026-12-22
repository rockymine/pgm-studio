using PgmStudio.Build.Builder;
using PgmStudio.Geom;
using PgmStudio.Geom.Render;
using PgmStudio.Render.Debug;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Api.Services;

/// <summary>Columns of a built world that share a name and a colour in a debug picture.</summary>
public sealed record DebugTone(string Label, string Color, IReadOnlyCollection<(int X, int Z)> Columns);

/// <summary>The ways a debug board colours a built world by the thing seen from above in each column.</summary>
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
        [PieceKinds.Stroke] = ("path", "#a8713f"),
        [PieceKinds.Flora] = ("flora", "#5fbf4a"),
        [PieceKinds.Tree] = ("tree", "#1f6b35"),
        [PieceKinds.Boulder] = ("boulder", "#8d8f98"),
        [PieceKinds.House] = ("house", "#e07b2d"),
        [PieceKinds.Fluid] = ("fluid", FluidColor),
        [PieceKinds.WaterLane] = ("fluid", FluidColor),
        [PieceKinds.Schematic] = ("schematic", "#e3c22f"),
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
        var groups = new Dictionary<(string Label, string Color), HashSet<(int X, int Z)>>();
        foreach (var (x, z) in record.Every.Select(entry => entry.Cell).Concat(built.Surface.Keys).Distinct())
        {
            var name = record.TopAt(x, z, held => held.Piece.Kind != PieceKinds.Marker) is not { } top ? ("not recorded", "#ff00ff") : by switch
            {
                Piece => ($"{Words(top.Piece.Kind)} {top.Piece.Unit}".TrimEnd(), Hashed($"{top.Piece.Kind}:{top.Piece.Unit}")),
                Stage => StageOf(record.BlockAt(x, top.Courses.Highest, z)?.Laid.Stage ?? BuildStages.Ground),
                _ => FamilyOf(top.Piece),
            };
            if (!groups.TryGetValue(name, out var columns)) groups[name] = columns = [];
            columns.Add((x, z));
        }
        return Ordered(groups);
    }

    private static IReadOnlyList<DebugTone> Ordered(Dictionary<(string Label, string Color), HashSet<(int X, int Z)>> groups) =>
        [.. groups.Select(group => new DebugTone(group.Key.Label, group.Key.Color, group.Value))
            .OrderByDescending(tone => tone.Columns.Count).ThenBy(tone => tone.Label, StringComparer.Ordinal)];

    private static (string Label, string Color) FamilyOf(PieceId piece) =>
        piece.OfTheGround ? ("ground", GroundColor)
        : Families.TryGetValue(piece.Kind, out var family) ? family
        : ("game piece", GamePieceColor);

    private static (string Label, string Color) StageOf(string stage) => (stage, Stages.GetValueOrDefault(stage, GroundColor));

    private static string Words(string kind) =>
        string.Concat(kind.Select(letter => char.IsUpper(letter) ? $" {char.ToLowerInvariant(letter)}" : $"{letter}"));

    private static string Hashed(string name)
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
    public static Dictionary<(int X, int Z), int> TopBlocks(BuiltWorld built)
    {
        var tones = new Dictionary<(int X, int Z), int>();
        foreach (var ((x, z), top) in WorldColumns.Tops(built.World)) tones[(x, z)] = BlockColor(built, x, top, z);
        return tones;
    }

    /// <summary>The colour of a block as the biome of its column tints it.</summary>
    public static int BlockColor(BuiltWorld built, int x, int y, int z)
    {
        var (id, data) = built.World.GetBlock(x, y, z);
        return Blocks.PackedRgbIn(id, data, built.World.GetBiome(x, z), x, z);
    }

    /// <summary>Paints the tones on a board, every tone outside <paramref name="only"/> in one grey.</summary>
    public static void Paint(DebugBoard board, IReadOnlyList<DebugTone> tones, IReadOnlySet<string>? only = null)
    {
        if (only is not null)
            board.Painted(tones.Where(tone => !only.Contains(tone.Label)).SelectMany(tone => tone.Columns), "everything else", RestColor);
        foreach (var tone in tones)
            if (only is null || only.Contains(tone.Label)) board.Painted(tone.Columns, tone.Label, tone.Color);
    }

    /// <summary>What walking to a column costs, by the measurement the columns are coloured by.</summary>
    public static readonly string[] ByWalk = ["placed", "distance", "drops"];

    private const int WalkBands = 8;
    private const int NearColor = 0x2f6d4f, FarColor = 0xe8c54e;

    /// <summary>The ground of a walk in equal bands of what reaching it costs, nearest first.</summary>
    public static IReadOnlyList<DebugTone> Walked(WalkGround ground, IReadOnlyDictionary<WalkPlace, WalkCost> field, string by)
    {
        int Read(WalkCost cost) => by switch { "distance" => cost.Distance, "drops" => cost.Drops, _ => cost.Blocks };
        var unit = by switch { "distance" => "blocks away", "drops" => "blocks fallen", _ => "blocks placed" };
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
