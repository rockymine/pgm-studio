using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Intent;
using PgmStudio.Build.Lay;
using PgmStudio.Build;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Minecraft;
using PgmStudio.Build.Paint;
using PgmStudio.Vocabulary;

namespace PgmStudio.Build.Reading;

/// <summary>What the stages after the ground read from a map besides its intent.</summary>
/// <param name="Shells">The building every wool room and spawn room is finished with.</param>
/// <param name="Paint">What the ground is painted with.</param>
/// <param name="Carves">What is carved out of the ground once it is painted.</param>
/// <param name="Props">Everything placed on the ground by hand.</param>
/// <param name="KeepClear">Cells drawn as not ground to dress, kept clear exactly.</param>
/// <param name="StackWater">The water the modifier stack made; null where there is none.</param>
/// <param name="Biome">The biome field every chunk takes its byte from; null leaves plains.</param>
/// <param name="Loadouts">The loadouts the stamped chests hold.</param>
/// <param name="StopAfter">The stage or carve the build ends with, or null.</param>
/// <param name="DoorsOf">The doors a wool room is cut with, or null when stated.</param>
/// <param name="PastRefusals">Whether a refusal at a stage's close leaves the build running.</param>
/// <param name="MoveKinds">The wool the ground ends in by move, or null.</param>
/// <param name="Lines">The map's placement lines.</param>
public sealed record BuildOptions(
    RoomShells Shells,
    MapPaint Paint,
    IReadOnlyList<Piece> Carves,
    IReadOnlyList<PlacedProp> Props,
    IReadOnlyCollection<Column> KeepClear,
    StackedWater? StackWater,
    BiomeField? Biome,
    ChestLoadouts Loadouts,
    string? StopAfter = null,
    Func<WoolIntent, IReadOnlyList<StatedDoor>>? DoorsOf = null,
    bool PastRefusals = false,
    StageWool? MoveKinds = null,
    IReadOnlyList<PlacementRuleJson>? Lines = null)
{
    /// <summary>Everything a layout states for the stages after its ground, with the places its paint rules name.</summary>
    public static BuildOptions OfSketch(string layoutJson, string? placesJson = null)
    {
        var paint = TerrainThemeScope.PaintOf(layoutJson, placesJson);
        return new BuildOptions(
            RoomStyleScope.StylesOf(layoutJson),
            paint,
            CarveReader.Of(layoutJson),
            DressingScope.PropsOf(layoutJson),
            [.. SketchRasterizer.KeepClearCells(layoutJson), .. paint.Rules.Where(rule => rule.KeepClear).SelectMany(rule => rule.Covered)],
            DressingScope.StackWaterOf(layoutJson),
            BiomeScope.FieldOf(layoutJson),
            ChestLoadouts.OfSketch(layoutJson),
            Lines: DressingScope.DocOf(layoutJson).Placement);
    }
}
