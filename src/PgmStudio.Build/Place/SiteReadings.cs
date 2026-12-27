using PgmStudio.Build.Brushes;
using PgmStudio.Build.Reading;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build;

/// <summary>What the recipes that depend on their surroundings are told of them.</summary>
public static class SiteReadings
{
    /// <summary>The bedrock round every copy of an enclosure, or nothing where none is left.</summary>
    public static SiteReading? Rim(BuildSite site, Piece piece)
    {
        var runs = ((EnclosureSettings)piece.Settings!).Copies.SelectMany(copy => copy.BedrockRuns(site.Ground.Columns))
            .Select(run => run with { YFloor = Math.Max(run.YFloor, 0), YTop = Math.Min(run.YTop, VoxelWorld.MaxHeight) }).Where(run => run.YTop > run.YFloor).ToList();
        if (runs.Count == 0) return null;
        var frame = new Frame(ColumnRect.Around(runs.Select(run => run.Cell)).Centre);
        var floor = runs.Min(run => run.YFloor);
        return new(new RimSettings([.. runs.SelectMany(run => Courses(frame.ToLocal(run.Cell), run.YFloor - floor, run.YTop - floor))]),
            new Placement(frame, new Height.Absolute(floor)));
    }

    /// <summary>An approach wall: from the floor of its layer over the highest ground it crosses.</summary>
    public static SiteReading Wall(BuildSite site, Piece piece)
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

    /// <summary>A piece that stands on the ground as it was laid, whatever was built on it since.</summary>
    public static SiteReading OnLaidGround(BuildSite site, Piece piece) => new(piece.Settings!, Ground: site.LaidGround);

    private static SiteReading Room(BuildSite site, Piece piece) => RoomOn(site.Terrain.SurfaceFor(((RoomSettings)piece.Settings!).Layer), piece);

    /// <summary>The room <paramref name="piece"/> on <paramref name="ground"/>, the first air course over each column.</summary>
    public static SiteReading RoomOn(IReadOnlyDictionary<Column, int> ground, Piece piece)
    {
        var room = (RoomSettings)piece.Settings!;
        var frame = piece.Placement.Frame;
        var floor = RoomFraming.SafeFloor(LevelUnder(ground, frame.ToMap(room.Plan[0])) - 1, room.Reach);
        return At(piece, floor, new HouseSettings(room.House is { } house ? house with { FloorY = floor } : null,
            room.Levels ? [.. LevelledBy(ground, piece).SelectMany(level => Courses(frame.ToLocal(level.Key), ground[level.Key] - floor, level.Value - floor))] : null,
            room.Layer));
    }

    /// <summary>The first air course over each column under a room, once its ground is level.</summary>
    public static IReadOnlyDictionary<Column, int> LevelledBy(IReadOnlyDictionary<Column, int> ground, Piece room) =>
        ((RoomSettings)room.Settings!).Plan.Select(room.Placement.Frame.ToMap)
            .Select(rect => (Level: LevelUnder(ground, rect), Cells: rect.Cells().Where(ground.ContainsKey)))
            .SelectMany(rect => rect.Cells, (rect, cell) => (Cell: cell, rect.Level))
            .GroupBy(at => at.Cell, at => at.Level).ToDictionary(cell => cell.Key, cell => cell.Max());

    private static int LevelUnder(IReadOnlyDictionary<Column, int> ground, ColumnRect rect) => Math.Max(1, GroundTops.Highest(ground, rect.Cells(), 1));

    /// <summary>A piece as high over its room's floor as stated over the ground, else on the ground.</summary>
    public static SiteReading OnRoomFloor(BuildSite site, Piece piece) => piece.Parent is not { } room ? new(piece.Settings!)
        : At(piece, ((Height.Absolute)site.Log.Listed(room)!.Placement.Height).Y + 1 + ((Height.Area)piece.Placement.Height).Difference, piece.Settings!);

    /// <summary>A marker over the build height.</summary>
    public static SiteReading OverBuildHeight(BuildSite site, Piece piece) => At(piece, site.MarkerFloor, piece.Settings!);

    /// <summary>How far the ground falls away under the pad of a control point.</summary>
    public static SiteReading ControlPoint(BuildSite site, Piece piece)
    {
        var point = (ControlPointSettings)piece.Settings!;
        var pad = GoalRecipes.ControlPoint(point);
        var level = Placer.FloorOf(site.Log, pad, piece.Placement, site.Terrain.Under(point.Layer))(piece.Placement.Frame.Origin);
        var ground = GroundOf(site, pad.Footprint.Select(piece.Placement.Frame.ToMap), point.Layer, StandingOn);
        return new(point with
        {
            Falls = [.. pad.Footprint.Select(cell => new ColumnCourse(cell, level - ground.GetValueOrDefault(piece.Placement.Frame.ToMap(cell), level)))],
        });
    }

    /// <summary>The line round the build areas, clear of them and of the ground, or nothing where none is left.</summary>
    public static SiteReading? Outline(BuildSite site, Piece piece)
    {
        var build = (BuildIntent)piece.Settings!;
        var hollow = Columns.Of(site.Enclosures.SelectMany(enclosure => enclosure.Void));
        var line = OutlineRecipe.Along(build.Areas.Where(area => StampSwitches.On(area.StampsOff, StampSwitches.Outline)).Ground(), build.Holes.Ground(),
            Columns.Of(site.Terrain.Ground.Keys).Except(hollow)).Columns;
        if (line.IsEmpty) return null;
        var middle = (Column)line.Bounds.Centre;
        return new(new OutlineSettings(line.Shifted(-middle.X, -middle.Z)), piece.Placement with { Frame = new Frame(middle) });
    }

    /// <summary>The build areas without their holes, where y 0 is still air.</summary>
    public static SiteReading? ZoneWater(BuildSite site, Piece piece)
    {
        var build = (BuildIntent)piece.Settings!;
        var zone = build.Areas.Ground().Except(build.Holes.Ground());
        var open = Columns.Where(zone.Bounds, column => zone.Contains(column) && BlockRead.Of(site.World, column.X, ZoneWaterRecipe.Course, column.Z).IsAir);
        if (open.IsEmpty) return null;
        var middle = (Column)open.Bounds.Centre;
        return new(new ZoneWaterSettings(open.Shifted(-middle.X, -middle.Z)), piece.Placement with { Frame = new Frame(middle) });
    }

    /// <summary>The wall that stands round a score box.</summary>
    public static SiteReading ScoreBox(BuildSite site, Piece piece)
    {
        var score = (ScoreBoxIntent)piece.Settings!;
        var frame = piece.Placement.Frame;
        var along = frame.ToLocal(score.Box.Footprint);
        var size = new BlockSize(along.Width, score.Box.Height, along.Depth);
        bool Stands(BlockPlace at)
        {
            var (x, z) = frame.ToMap((at.X, at.Z));
            return !BlockRead.Of(site.World, x, score.Box.MinY + at.Y, z).IsAir;
        }
        return new(new ScoreBoxSettings(size, TeamColours.SlugOf(score.Team, site.Map.Intent.Teams), ScoreBoxRecipe.Reach(size).Where(Stands).ToHashSet()));
    }

    /// <summary>The stated sign holders round the pad at its course, or the default stand at the first clear one.</summary>
    public static SiteReading Observer(BuildSite site, Piece piece)
    {
        var intent = site.Map.Intent;
        var (name, authors) = (intent.Meta?.Name ?? "", (intent.Meta?.Authors ?? []).Select(author => author.Name).Where(name => !string.IsNullOrWhiteSpace(name)).ToList());
        var (frame, course) = (piece.Placement.Frame, ((Height.Absolute)piece.Placement.Height).Y);
        if (((ObserverIntent)piece.Settings!).SignHolders is { } stated)
            return At(piece, course, new ObserverSettings([.. stated.Select(holder => new HolderPlace(
                ObserverRecipe.Facing(SideWords.OfWord(holder.Facing) ?? Side.South, frame.ToLocal(ObjectiveFootprint.AnchorCell(holder.Point))),
                Column.AxisHolding(holder.Point.Y) - course))], null, name, authors, intent.Gamemodes));
        var sides = site.Standing.ObserverFacing().Sides;
        return At(piece, RoomFraming.SafeFloor(ClearFloorAt(site.World, frame.ToMap(ObserverRecipe.Footprint(sides)), course)), ObserverRecipe.Default(sides, name, authors, intent.Gamemodes));
    }

    /// <summary>A room on its floor, or a building with its front door cut, or nothing where none is stated.</summary>
    public static SiteReading? House(BuildSite site, Piece piece) => piece.Settings is RoomSettings ? Room(site, piece)
        : HouseSite.Of(site.Dressing.Context, piece) is not { } read ? null : At(piece, read.FloorY, new HouseSettings(read.Stated)
        {
            Opened = [.. read.Digs(site.World).Cleared.Select(place => piece.Placement.Frame.ToLocal(place.Column) is var at ? new BlockPlace(at.X, place.Y - read.FloorY, at.Z) : default)],
        });

    /// <summary>A chest: at the course a prop states or on the ground under it, and as read for every other.</summary>
    public static SiteReading Chest(BuildSite site, Piece piece) => piece.Settings is not ChestProp chest ? new(piece.Settings!)
        : new ChestSettings(chest.Items, Lid: false, OnGround: chest.Course is null) is var settings && chest.Course is { } stated ? At(piece, stated, settings)
        : OnFoot(site, piece, settings, ChestRecipes.Build(settings));

    /// <summary>A tree on the lowest ground under its foot.</summary>
    public static SiteReading Tree(BuildSite site, Piece piece)
    {
        var tree = new TreeSettings(((TreeProp)piece.Settings!).Style, ((TreeProp)piece.Settings!).Seed);
        return OnFoot(site, piece, tree, TreeRecipe.Build(tree));
    }

    /// <summary>A stated recipe at its course, or its height over the lowest ground or bed under its foot.</summary>
    public static SiteReading Stated(BuildSite site, Piece piece)
    {
        var stated = (RecipeProp)piece.Settings!;
        var built = StatedRecipe.Build(stated.Style);
        return stated.Course is { } course ? At(piece, course, stated.Style) with { Built = built }
            : OnFoot(site, piece, stated.Style, built, (stated.Height as Height.Area)?.Difference ?? 0);
    }

    /// <summary>A boulder at the angle of the ground where it was drawn, on the bed of any water or lava.</summary>
    public static SiteReading Boulder(BuildSite site, Piece piece)
    {
        var boulder = (BoulderProp)piece.Settings!;
        var ground = site.Dressing.Context.GroundFor(boulder);
        var settings = new BoulderSettings(boulder.Style, boulder.Seed, SurfaceGradient.Rise(ground, boulder.X, boulder.Z));
        var built = BoulderRecipe.Build(settings);
        var foot = built.Foot;
        int Bed(Column column) => StandsAt(site, piece, ground, column);
        int? Lowest(Frame frame) => foot.Select(cell => frame.ToMap(cell)).Where(ground.ContainsKey).Select(cell => (int?)Bed(cell)).Min();

        var drawn = boulder.ToFrame();
        var over = ground.ContainsKey(drawn.Origin) && Lowest(drawn) is { } bedded ? Bed(drawn.Origin) - bedded : 0;
        return At(piece, (Lowest(piece.Placement.Frame) ?? Placer.NoGround) + over, settings) with { Built = built };
    }

    /// <summary>A cloud at the course it states.</summary>
    public static SiteReading Cloud(BuildSite site, Piece piece)
    {
        var cloud = (CloudProp)piece.Settings!;
        return At(piece, cloud.Course ?? 0, new CloudSettings(cloud.Form, cloud.Reach, cloud.Seed));
    }

    private static SiteReading OnFoot(BuildSite site, Piece piece, object settings, Stamp built, int over = 0)
    {
        var ground = site.Dressing.Context.GroundFor((PlacedProp)piece.Settings!);
        return At(piece, built.Foot.Select(cell => piece.Placement.Frame.ToMap(cell)).Where(ground.ContainsKey).Select(cell => StandsAt(site, piece, ground, cell))
            .DefaultIfEmpty(Placer.NoGround).Min() + over, settings) with { Built = built };
    }

    private static int StandsAt(BuildSite site, Piece piece, IReadOnlyDictionary<Column, int> ground, Column column) =>
        piece.Placement.Writes == Writes.Wade ? StandingWater.BedUnder(site.World, column.X, ground[column], column.Z) : ground[column];

    /// <summary>The ground over a carve.</summary>
    public static SiteReading Carve(BuildSite site, Piece piece)
    {
        var (carve, frame) = ((CarveSpec)piece.Settings!, piece.Placement.Frame);
        var ground = new CarveGround((x, z) => site.Terrain.Ground.TryGetValue(frame.ToMap((x, z)), out var top) ? top : null);
        return new(new CarveSettings(carve, [.. carve.Areas.Where(area => area.Images.Contains(piece.Id.Image)).Select(area => area.Drawn)], ground));
    }

    /// <summary>What a carve opened, run by run, with what stands under and over each, or nothing where it opened nothing.</summary>
    public static SiteReading? CaveDressing(BuildSite site, Piece piece)
    {
        if (site.Log.Steps.LastOrDefault(step => step.Piece == piece.Parent) is not { } carved) return null;
        var frame = piece.Placement.Frame;
        CaveRun Run(Column at, int floor, int top)
        {
            var (under, over) = (Cover.Below(site.World, at.X, floor, at.Z), Cover.Above(site.World, at.X, top - 1, at.Z, within: 1).Until);
            var stands = under is { Count: 0, Until: { } on } && !on.Is(BlockGroups.Named(BlockGroups.Water)!) && on.Id is not (Blocks.Bedrock or Blocks.Ladder);
            return new CaveRun(frame.ToLocal(at), floor, top, stands, over is { } roof && !roof.Is(BlockGroups.Named(BlockGroups.Water)!), under.Count);
        }
        var runs = carved.Columns.SelectMany(at => carved.CoursesAt(at).Runs().Select(run => Run(at, run.Floor, run.TopCourse + 1))).ToList();
        return new(new CaveDressingSettings(((CaveDressing)piece.Settings!).Seed, runs,
            (x, z) => frame.ToMap((x, z)) is var at ? site.Map.Fold.Canonical(at.X, at.Z) : default));
    }

    /// <summary>The columns and level of a fluid, or nothing where it finds no ground.</summary>
    public static SiteReading? Fluid(BuildSite site, Piece piece) =>
        (piece.Settings is StackedWater water ? FluidSite.Of(site, piece, water) : FluidSite.Of(site, piece, (FluidProp)piece.Settings!)) is { } fluid ? At(piece, 0, fluid) : null;

    /// <summary>The lowest course from <paramref name="wanted"/> up with nothing standing in it or over it within <paramref name="footprint"/>.</summary>
    public static int ClearFloorAt(VoxelWorld world, ColumnRect footprint, int wanted) =>
        Columns.Of(footprint).Select(cell => BlockRead.Top(world, cell.X, cell.Z)?.At.Y + 1 ?? wanted).Append(wanted).Max();

    private static int? StandingOn(WorldProvenance record, int x, int z, int below) => HeightDifference.Ground(record, x, z, below)?.Standing;

    private static Dictionary<Column, int> GroundOf(BuildSite site, IEnumerable<Column> columns, string? layer, Func<WorldProvenance, int, int, int, int?> read)
    {
        var over = site.Terrain.Under(layer);
        return columns.Distinct().Select(column => (Column: column, Course: read(site.LaidGround, column.X, column.Z, over?.GetValueOrDefault(column, int.MaxValue) ?? int.MaxValue)))
            .Where(at => at.Course is not null).ToDictionary(at => at.Column, at => at.Course!.Value);
    }

    private static IEnumerable<BlockPlace> Courses(Column column, int from, int to) => ColumnRect.Around([column]).Box(from, to - 1).Blocks();

    private static SiteReading At(Piece piece, int course, object settings) => new(settings, piece.Placement with { Height = new Height.Absolute(course) });
}
