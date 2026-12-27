using PgmStudio.Build.Place;
using PgmStudio.Build.Brushes;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Recipes.Houses;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using static PgmStudio.Build.Place.SiteReadings;

namespace PgmStudio.Build.Recipes.Walls;

/// <summary>How an approach wall stands on the ground.</summary>
public static class WallSite
{
    /// <summary>An approach wall: from the floor of its layer over the highest ground it crosses.</summary>
    public static SiteReading Read(BuildSite site, Piece piece)
    {
        var wall = (WallStructure)piece.Settings!;
        var cells = wall.Cells().ToList();
        var feet = GroundOf(site, cells, wall.Layer, HeightDifference.GroundFoot);
        var foot = cells.Min(cell => feet.GetValueOrDefault(cell));
        return At(piece, foot, new WallSettings([.. cells.Select(cell => new ColumnCourse(piece.Placement.Frame.ToLocal(cell), feet.GetValueOrDefault(cell) - foot))],
            WallTop(GroundOf(site, cells, wall.Layer, StandingOn), cells, wall.TopY) - foot));
    }

    /// <summary>The top course of an approach wall over the highest ground it crosses, or <paramref name="topY"/> over none.</summary>
    public static int WallTop(IReadOnlyDictionary<Column, int> surfaceTop, IEnumerable<Column> cells, int topY)
    {
        var standing = GroundTops.Highest(surfaceTop, cells, topY - RoomFrames.WallCourses + 1);
        return Math.Clamp(standing + RoomFrames.WallCourses - 1, 0, VoxelWorld.MaxHeight - 1);
    }
}
