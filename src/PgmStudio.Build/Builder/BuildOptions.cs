using PgmStudio.Intent;
using PgmStudio.Build.Lay;
using PgmStudio.Build;
using PgmStudio.World;
using PgmStudio.Geom;
using PgmStudio.Geom.Relief;
using PgmStudio.Minecraft;
using PgmStudio.Build.Dressing;
using PgmStudio.Build.Painting;
using PgmStudio.Build.Stamping;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Build.Builder;

/// <summary>What the stages after the ground read from a map besides its intent.</summary>
/// <param name="Shells">The building every wool room and spawn room is finished with.</param>
/// <param name="Symmetry">The frame every prop is fanned through and paint cell folded into.</param>
/// <param name="ThemeAt">The paint a cell of a layer takes.</param>
/// <param name="Carves">What is carved out of the ground once it is painted.</param>
/// <param name="Props">Everything placed on the ground by hand.</param>
/// <param name="KeepClear">Cells drawn as not ground to dress, kept clear exactly.</param>
/// <param name="StackWater">The water the modifier stack made; null where there is none.</param>
/// <param name="Biome">The biome field every chunk takes its byte from; null leaves plains.</param>
/// <param name="Loadouts">The loadouts the stamped chests hold.</param>
/// <param name="StopAfter">The stage or <see cref="StagedCarve.Name"/> the build ends with, or null.</param>
/// <param name="DoorsOf">The doors a wool room is cut with, or null when stated.</param>
public sealed record BuildOptions(
    RoomShells Shells,
    Fold Symmetry,
    Func<string, int, int, CellPaint> ThemeAt,
    IReadOnlyList<StagedCarve> Carves,
    IReadOnlyList<PlacedProp> Props,
    IReadOnlyCollection<(int X, int Z)> KeepClear,
    StackedWater? StackWater,
    BiomeField? Biome,
    ChestLoadouts Loadouts,
    string? StopAfter = null,
    Func<WoolIntent, IReadOnlyList<StatedDoor>>? DoorsOf = null)
{
    /// <summary>Everything a layout states for the stages after its ground, with the places its paint rules name.</summary>
    public static BuildOptions OfSketch(string layoutJson, string? placesJson = null)
    {
        var stated = SketchLayout.Stated(layoutJson);
        return new BuildOptions(
            RoomStyleScope.StylesOf(layoutJson),
            DressingScope.SymmetryOf(layoutJson),
            TerrainThemeScope.ThemeAt(layoutJson, placesJson),
            SketchRasterizer.CarvesOf(stated),
            DressingScope.PropsOf(layoutJson),
            SketchRasterizer.KeepClearCells(SketchLayout.Parse(layoutJson)),
            DressingScope.StackWaterOf(layoutJson),
            BiomeScope.FieldOf(layoutJson),
            ChestLoadouts.OfSketch(layoutJson));
    }
}
