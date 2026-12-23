using PgmStudio.Build.Stamping;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds the structures whose recipe is told what stands around them.</summary>
public static class StructureOperations
{
    /// <summary>Raises an approach wall from the floor of its layer over the highest ground it crosses.</summary>
    public static void Wall(BuildSite site, Piece piece, WallStructure wall)
    {
        var cells = wall.Cells().ToList();
        var floor = site.Terrain.FloorFor(wall.Layer);
        var foot = cells.Min(cell => floor.GetValueOrDefault(cell));
        var frame = piece.Placement.Frame;
        site.Lay(piece with { Placement = new Placement(frame, new Height.Absolute(foot)) }, settings: new WallSettings(
            [.. cells.Select(cell => (frame.ToLocal(cell), floor.GetValueOrDefault(cell) - foot))],
            WallTop(site.Terrain.SurfaceFor(wall.Layer), cells, wall.TopY) - foot));
    }

    /// <summary>The top course of an approach wall over the highest ground it crosses, or <paramref name="topY"/> over none.</summary>
    public static int WallTop(IReadOnlyDictionary<(int X, int Z), int> surfaceTop, IEnumerable<(int X, int Z)> cells, int topY)
    {
        var standing = PositionSnap.SurfaceYOver(surfaceTop, cells.Select(cell => (Column)cell), topY - RoomFrames.WallCourses + 1);
        return Math.Clamp(standing + RoomFrames.WallCourses - 1, 0, VoxelWorld.MaxHeight - 1);
    }

    /// <summary>Lays the line round the build areas, clear of them and of the ground.</summary>
    public static void Outline(BuildSite site, Piece piece, BuildIntent build)
    {
        var hollow = Columns.Of(site.Enclosures.SelectMany(enclosure => enclosure.Void).Select(cell => (Column)cell));
        var line = OutlineRecipe.Along(build.Areas.Where(area => StampSwitches.On(area.StampsOff, StampSwitches.Outline)).Ground(), build.Holes.Ground(),
            Columns.Of(site.Terrain.Ground.Keys.Select(cell => (Column)cell)).Except(hollow)).Columns;
        if (line.IsEmpty) return;
        var middle = (Column)line.Bounds.Centre;
        site.Lay(piece with { Placement = piece.Placement with { Frame = new Frame(middle) } },
            settings: new OutlineSettings(line.Shifted(-middle.X, -middle.Z)));
    }

    /// <summary>Sets a score box into the wall that stands round it, and closes it where none does.</summary>
    public static void ScoreBox(BuildSite site, Piece piece, ScoreBoxIntent score)
    {
        var frame = piece.Placement.Frame;
        var along = frame.ToLocal(score.Box.Footprint);
        var size = new BlockSize(along.Width, score.Box.Height, along.Depth);
        bool Stands((int X, int Y, int Z) at)
        {
            var (x, z) = frame.ToMap((at.X, at.Z));
            return site.World.GetBlock(x, score.Box.MinY + at.Y, z).Id != Blocks.Air;
        }
        site.Lay(piece, settings: new ScoreBoxSettings(size, TeamColours.SlugOf(score.Team, site.Map.Intent.Teams),
            ScoreBoxRecipe.Reach(size).Where(Stands).ToHashSet()));
    }

    /// <summary>Stands the observer stand at its stated height, or over what is built there.</summary>
    public static void Observer(BuildSite site, Piece piece, ObserverIntent observer)
    {
        var intent = site.Map.Intent;
        var sides = site.Standing.ObserverFacing().Sides;
        var footprint = piece.Placement.Frame.ToMap(ObserverRecipe.Footprint(sides));
        var floor = RoomFraming.SafeFloor(ClearFloorAt(site.World, footprint, ((Height.Absolute)piece.Placement.Height).Y));
        site.Lay(piece with { Placement = piece.Placement with { Height = new Height.Absolute(floor) } }, settings: new ObserverSettings(sides, intent.Meta?.Name ?? "",
            [.. (intent.Meta?.Authors ?? []).Select(author => author.Name).Where(name => !string.IsNullOrWhiteSpace(name))], intent.Gamemodes));
    }

    /// <summary>The lowest course from <paramref name="wanted"/> up with nothing standing in it or over it within <paramref name="footprint"/>.</summary>
    public static int ClearFloorAt(VoxelWorld world, ColumnRect footprint, int wanted) =>
        footprint.Box(wanted, VoxelWorld.MaxHeight - 1).Blocks().Where(at => world.GetBlock(at.X, at.Y, at.Z).Id != Blocks.Air)
            .Select(at => at.Y + 1).DefaultIfEmpty(wanted).Max();
}
