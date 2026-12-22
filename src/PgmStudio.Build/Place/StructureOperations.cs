using PgmStudio.Build.Sketch;
using PgmStudio.Build.Stamping;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>Builds the structures of a match that are neither a room nor a goal.</summary>
public static class StructureOperations
{
    /// <summary>Raises an approach wall from the floor of its layer over the highest ground it crosses.</summary>
    public static void Wall(BuildSite site, Piece piece, WallStructure wall)
    {
        var cells = wall.Cells().ToList();
        var surface = site.Terrain.SurfaceFor(wall.Layer);
        var floor = site.Terrain.FloorFor(wall.Layer);
        var top = StructureStamper.WallTop(surface, cells, wall.TopY);
        var foot = cells.Min(cell => floor.GetValueOrDefault(cell));
        var frame = piece.Placement.Frame;
        site.Place(StructureStamper.Wall(cells.Select(cell => (frame.ToLocal(cell), floor.GetValueOrDefault(cell) - foot)), top - foot),
            piece with { Placement = new Placement(frame, new Height.Absolute(foot)) });

        var proud = StructureStamper.WallCoursesProud(surface, cells, top);
        if (proud > RoomFrames.WallCoursesMax)
            site.Answers.Add(new Finding(LayoutRules.WallHeight,
                $"approach wall '{piece.Id.Unit}' from ({wall.Start.X}, {wall.Start.Z}) to ({wall.End.X}, {wall.End.Z}) "
                + $"stands {proud} blocks above the ground at its lowest column, "
                + $"more than {RoomFrames.WallCoursesMax} blocks",
                Severity.Complaint, Subjects: [piece.Id.Unit]));
    }

    /// <summary>Lays an iron cube on the ground as it was before any piece.</summary>
    public static void IronCube(BuildSite site, Piece piece, CubeSettings cube) =>
        site.Place(StructureStamper.IronCube(cube.Size), piece, cube.Layer, site.LaidGround);

    /// <summary>Lays a chest with its loadout.</summary>
    public static void Chest(BuildSite site, Piece piece, ChestSettings chest) =>
        site.Place(DefenseChest.Chest(chest.Facing, site.Map.Options.Loadouts.Of(chest.Loadout)), piece, chest.Layer);

    /// <summary>Lays an entrance line over the ground it crosses.</summary>
    public static void RedstoneLine(BuildSite site, Piece piece, RedstoneLine line)
    {
        var frame = piece.Placement.Frame;
        site.Place(StructureStamper.RedstoneLine(frame.ToLocal((line.X1, line.Z1)), frame.ToLocal((line.X2, line.Z2))), piece, line.Layer);
    }

    /// <summary>Lays the line round the build areas, clear of them and of the ground.</summary>
    public static void Outline(BuildSite site, Piece piece, BuildIntent build)
    {
        var outline = BuildMarkerStamper.MarkerCells(
            Columns.Of(build.Areas.Where(area => StampSwitches.On(area.StampsOff, StampSwitches.Outline)).SelectMany(area => area.Cells()).Select(column => (Column)column)),
            build.Holes.Select(RegionSpan.Blocks), GroundOverTheBottom(site));
        if (outline.Count == 0) return;
        var frame = new Frame(ColumnRect.Around(outline).Centre);
        site.Place(BuildMarkerStamper.Outline(outline.Select(cell => ((int X, int Z))frame.ToLocal(cell))),
            piece with { Placement = piece.Placement with { Frame = frame } });
    }

    /// <summary>Stands a flag's banner at its post.</summary>
    public static void Banner(BuildSite site, Piece piece, BannerSettings banner) =>
        site.Place(FlagStamper.Banner(banner.Color, banner.Yaw), piece, banner.Layer);

    /// <summary>Lays the pad an item spawner drops on.</summary>
    public static void SpawnerPad(BuildSite site, Piece piece, SpawnerIntent spawner)
    {
        if (Blocks.FromMaterial(spawner.Pad) is { } block && SpawnPad.Marking(spawner.At) is { } pad)
            site.Place(PadStamp.Pad(pad.Size, block.Id, block.Data), piece);
    }

    /// <summary>Sets a score box into the wall that stands round it, and closes it where none does.</summary>
    public static void ScoreBox(BuildSite site, Piece piece, ScoreBoxIntent score)
    {
        if (!score.Box.Size.IsSolid) return;
        var frame = piece.Placement.Frame;
        var along = frame.ToLocal(score.Box.Footprint);
        var size = new BlockSize(along.Width, score.Box.Height, along.Depth);
        bool Stands((int X, int Y, int Z) at)
        {
            var (x, z) = frame.ToMap((at.X, at.Z));
            return site.World.GetBlock(x, score.Box.MinY + at.Y, z).Id != Blocks.Air;
        }
        var color = TeamColours.DamageOf(score.Team, site.Map.Intent.Teams);
        site.Place(StructureStamper.ScoreBox(size, StructureStamper.ScoreBoxPassage(size, Stands), color, Stands), piece);
    }

    /// <summary>Stands the observer stand at its stated height, or over what is built there.</summary>
    public static void Observer(BuildSite site, Piece piece, ObserverIntent observer)
    {
        var (x, z) = piece.Placement.Frame.Origin;
        var (sides, _) = site.Standing.ObserverFacing();
        var stated = RoomFraming.SafeFloor((int)Math.Round(observer.Point.Y, MidpointRounding.AwayFromZero));
        var floor = RoomFraming.SafeFloor(ObserverStandStamper.ClearFloorAt(site.World, ObserverStandStamper.Footprint(x, z, sides), stated));
        if (floor != stated)
            site.Answers.Add(new Finding(ExportRules.ObserverSeated,
                $"the observer stand at ({x}, {z}) is stated at y{stated} "
                + $"and the layout builds up to y{floor - 1} there",
                Severity.Complaint, Subjects: ["observer"]));

        var intent = site.Map.Intent;
        var authors = intent.Meta?.Authors.Select(author => author.Name).Where(name => !string.IsNullOrWhiteSpace(name)).ToList() ?? [];
        if (authors.Count == 0)
            site.Answers.Add(new Finding(ExportRules.NoAuthor,
                "the map has no author in `meta.authors`",
                Severity.Complaint, Field: "meta.authors", Subjects: ["observer"]));
        site.Place(ObserverStandStamper.Stand(sides, intent.Meta?.Name ?? "", authors, intent.Gamemodes),
            piece with { Placement = piece.Placement with { Height = new Height.Absolute(floor) } });
    }

    private static IReadOnlyDictionary<(int X, int Z), int> GroundOverTheBottom(BuildSite site)
    {
        if (site.Enclosures.Count == 0) return site.Terrain.Ground;
        var hollow = site.Enclosures.SelectMany(enclosure => enclosure.Void).ToHashSet();
        return site.Terrain.Ground.Where(column => !hollow.Contains(column.Key)).ToDictionary(column => column.Key, column => column.Value);
    }
}
