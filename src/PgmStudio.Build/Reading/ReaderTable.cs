using PgmStudio.Build.Place;
using PgmStudio.Build.Recipes.Fluids;
using PgmStudio.Build.Recipes.Enclosures;
using PgmStudio.Build.Recipes.Observers;
using PgmStudio.Build.Recipes.Markers;
using PgmStudio.Build.Recipes.Stated;
using PgmStudio.Build.Recipes.ControlPoints;
using PgmStudio.Build.Recipes.Cores;
using PgmStudio.Build.Recipes.Destroyables;
using PgmStudio.Build.Recipes.ZoneWaters;
using PgmStudio.Build.Recipes.Outlines;
using PgmStudio.Build.Recipes.FlagPosts;
using PgmStudio.Build.Recipes.RedstoneLines;
using PgmStudio.Build.Recipes.IronCubes;
using PgmStudio.Build.Recipes.WoolMonuments;
using PgmStudio.Build.Recipes.Keepers;
using PgmStudio.Build.Recipes.Spawners;
using PgmStudio.Build.Recipes.Pads;
using PgmStudio.Build.Recipes.Chests;
using PgmStudio.Build.Recipes.WoolSpawns;
using PgmStudio.Build.Lay;
using PgmStudio.Build.Paint;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Build.Reading;

/// <summary>One kind of statement in a document and the pieces it becomes.</summary>
/// <param name="Document">The document it is stated in, one of <see cref="MapDocumentNames"/>.</param>
/// <param name="Field">Its field in that document.</param>
/// <param name="Words">What it becomes, as <see cref="PieceKinds"/> words.</param>
/// <param name="Folded">Whether the symmetry copies it for the other teams.</param>
/// <param name="Pieces">The pieces of every such statement, team images included.</param>
public sealed record ReaderRow(string Document, string Field, IReadOnlyList<string> Words, bool Folded, Func<ReadMap, IEnumerable<Piece>> Pieces);

/// <summary>The documents a map is read from, by the names the reader table gives them.</summary>
public static class MapDocumentNames
{
    /// <summary>The game settings.</summary>
    public const string Intent = "intent";

    /// <summary>The sketch layout.</summary>
    public const string Layout = "layout";
}

/// <summary>Which statement becomes which piece, one row a kind of statement, in build order.</summary>
public static class ReaderTable
{
    private const string Pieces = "dressing.pieces";

    /// <summary>Every row, in the order its pieces are built.</summary>
    public static readonly IReadOnlyList<ReaderRow> Rows =
    [
        Drawn("layers", true, [PieceKinds.Shape], map => Moved(map, PieceKinds.Shape)),
        Drawn("rooms", false, [PieceKinds.Room], map => Moved(map, PieceKinds.Room)),
        Drawn("modifiers", false, [PieceKinds.Modifier], map => Moved(map, PieceKinds.Modifier)),
        Drawn("layers", false, [PieceKinds.Fix], map => Moved(map, PieceKinds.Fix)),
        Drawn("pieces", false, PieceKinds.All, DrawnPieces),
        Drawn("layers", false, [PieceKinds.Ground], map => Laid(map, [GroundPieces.Rest])),
        Drawn("layers", false, [PieceKinds.Enclosure], Enclosures),
        Stated("wools", true, [PieceKinds.House], Wools),
        Stated("spawns", true, [PieceKinds.House, PieceKinds.IronCube], Spawns),
        Stated("walls", true, [PieceKinds.Wall], Walls),
        Stated("ironCubes", true, [PieceKinds.IronCube], IronCubes),
        Stated("wools", true, [PieceKinds.WoolSpawn], WoolSpawns),
        Stated("spawns", true, [PieceKinds.SpawnPoint], SpawnPoints),
        Stated("wools", true, [PieceKinds.WoolMonument], WoolMonuments),
        Stated("chests", true, [PieceKinds.Chest], Chests),
        Stated("redstoneLines", true, [PieceKinds.RedstoneLine], RedstoneLines),
        Stated("wools", true, [PieceKinds.RedstoneLine], RoomLines),
        Stated("build.areas", true, [PieceKinds.Outline], Outline),
        Stated("destroyables", true, [PieceKinds.Destroyable], Destroyables),
        Stated("destroyables", true, [PieceKinds.Chest], DestroyableChests),
        Stated("cores", true, [PieceKinds.Core], Cores),
        Stated("cores", true, [PieceKinds.Chest], CoreChests),
        Stated("controlPoints", true, [PieceKinds.ControlPoint], ControlPoints),
        Stated("flags.posts", true, [PieceKinds.FlagPost], FlagPosts),
        Stated("scoreBoxes", true, [PieceKinds.ScoreBox], ScoreBoxes),
        Stated("wools", true, [PieceKinds.Marker], WoolMarkers),
        Stated("destroyables", true, [PieceKinds.Marker], DestroyableMarkers),
        Stated("cores", true, [PieceKinds.Marker], CoreMarkers),
        Stated("controlPoints", true, [PieceKinds.Marker], ControlPointMarkers),
        Stated("spawners", true, [PieceKinds.Spawner], Spawners),
        Stated("shops", true, [PieceKinds.Keeper], KeeperPieces),
        Drawn("themes", true, [PieceKinds.Paint], map => Themes(map, PieceKinds.Paint, _ => true)),
        Drawn("modifiers", true, [PieceKinds.Carve], map => map.Options.Carves),
        Drawn("modifiers", false, [PieceKinds.Fluid], StackWater),
        Piece(PieceKinds.Fluid),
        Drawn("paint", true, [PieceKinds.Paint, PieceKinds.Path], map => PaintRules(map, BuildStages.Fluids, rule => rule is { Grows: false, Late: false })),
        Piece(PieceKinds.House),
        Piece(PieceKinds.Boulder),
        Piece(PieceKinds.Tree),
        Piece(PieceKinds.Object),
        Piece(PieceKinds.Chest),
        Piece(PieceKinds.Cloud),
        Drawn("paint", true, [PieceKinds.Paint, PieceKinds.Path], map => PaintRules(map, BuildStages.Populate, rule => rule is { Grows: false, Late: true })),
        Drawn("paint", true, [PieceKinds.Flora], map => PaintRules(map, BuildStages.Populate, rule => rule.Grows)),
        Stated("observer", false, [PieceKinds.Observer], Observer),
        Drawn("themes", true, [PieceKinds.Soil], map => Themes(map, PieceKinds.Soil, _ => true)),
        Drawn("biome", false, [PieceKinds.Biome], Biome),
        Stated("build.areas", true, [PieceKinds.ZoneWater], ZoneWater),
    ];

    /// <summary>When a kind of piece is placed among the others, low first, or null for a word no piece has.</summary>
    public static int? PlaceOfPiece(string kind) =>
        Rows.Index().Where(row => row.Item.Field == Pieces && row.Item.Words.Contains(kind)).Select(row => (int?)row.Index).FirstOrDefault();

    /// <summary>The record a piece of <paramref name="kind"/> is placed over: every step but those of the pieces placed after its kind.</summary>
    public static WorldProvenance Before(WorldProvenance record, string kind) => PlaceOfPiece(kind) is not { } place ? record
        : record.Only(step => step.Stage != BuildStages.Populate || PlaceOfPiece(step.Piece.Kind) is not { } other || other <= place);

    private static ReaderRow Stated(string field, bool folded, IReadOnlyList<string> words, Func<ReadMap, IEnumerable<Piece>> pieces) =>
        new(MapDocumentNames.Intent, field, words, folded, pieces);

    private static ReaderRow Drawn(string field, bool folded, IReadOnlyList<string> words, Func<ReadMap, IEnumerable<Piece>> pieces) =>
        new(MapDocumentNames.Layout, field, words, folded, pieces);

    private static ReaderRow Piece(string word) => Drawn(Pieces, true, [word], map => PlacedPieces.Of(map, word));

    private static IEnumerable<Piece> Laid(ReadMap map, IEnumerable<PieceId> pieces) =>
        pieces.Select(piece => new Piece(piece, Everywhere, Settings: new GroundSettings(map.Ground.MovesOf(piece))));

    private static IEnumerable<Piece> Moved(ReadMap map, string word) =>
        Laid(map, map.Ground.PieceMoves.Select(move => move.Piece).Where(piece => piece.Kind == word).Distinct().Except(map.Ground.DrawnPieceIds));

    private static IEnumerable<Piece> DrawnPieces(ReadMap map) =>
        Laid(map, map.Ground.DrawnPieceIds.Except(map.Ground.Enclosures.Select(enclosure => enclosure.Piece)));

    private static IEnumerable<Piece> Enclosures(ReadMap map) => map.Ground.Enclosures.GroupBy(enclosure => enclosure.Piece)
        .Select(copies => new Piece(copies.Key, Everywhere, Settings: new EnclosureSettings([.. copies], map.Ground.MovesOf(copies.Key))));

    private static IEnumerable<Piece> StackWater(ReadMap map) => map.Options.StackWater is { Columns.Count: > 0 } water
        ? [new Piece(FluidOperations.StackWaterPiece, Everywhere, Settings: water)] : [];

    private static IEnumerable<Piece> Biome(ReadMap map) =>
        (map.Options.Biome ?? (map.Options.Paint.Rules.Any(rule => rule.Biome is not null) ? new SolidBiome() : null)) is { } field
            ? [new Piece(new PieceId(PieceKinds.Biome, PieceKinds.Biome, 0), Everywhere, Settings: field)] : [];

    private static IEnumerable<Piece> Themes(ReadMap map, string word, Func<ThemePaint, bool> lays) =>
        from theme in map.Options.Paint.Themes
        where lays(theme.Theme)
        from image in map.Options.Paint.Images.Index()
        select new Piece(new PieceId(word, theme.Name, image.Index), new Placement(image.Item, Height.OnGround, Writes.Yield), Settings: map.Options.Paint);

    private static IEnumerable<Piece> PaintRules(ReadMap map, string stage, Func<PaintRule, bool> among)
    {
        if (map.Options.Paint is not { Rules: { Count: > 0 } all, Images: var images }) return [];
        var rules = all.Where(among).ToList();
        var settings = new PaintRules(rules, stage);
        return from rule in rules
               from image in images.Index()
               select new Piece(rule.PieceOn(image.Index), new Placement(image.Item, Height.OnGround, Writes.Yield), Settings: settings,
                   Shape: rule.Areas.ElementAtOrDefault(image.Index)?.Line);
    }

    private static IEnumerable<Piece> Wools(ReadMap map) => (map.Intent.Wools ?? []).Select(wool => RoomPieces.Of(map, wool));

    private static IEnumerable<Piece> Spawns(ReadMap map) => map.Intent.Spawns.SelectMany(spawn =>
    {
        var room = RoomFraming.SpawnRoom(spawn, map.Options.Shells.Spawn?.Style);
        return room.Iron.Zip(spawn.Iron).Where(cube => cube.First.Placeable).Select((cube, index) => Cube(
                new PieceId(PieceKinds.IronCube, $"{spawn.Stamp.Unit}:{index}", spawn.Stamp.Image), cube.First.MinX, cube.First.MinZ, cube.First.Size,
                cube.Second.Layer ?? spawn.Layer, spawn.Stamp.For(PieceKinds.House)))
            .Prepend(RoomPieces.Of(map, spawn));
    });

    private static IEnumerable<Piece> Walls(ReadMap map) => map.Intent.Walls
        .Where(wall => StampSwitches.On(wall.StampsOff, StampSwitches.Wall) && wall.Cells().Any())
        .Select(wall => new Piece(wall.Stamp, new Placement(new Frame(ColumnRect.Around(wall.Cells()).Centre), new Height.Absolute(0)), Settings: wall));

    private static IEnumerable<Piece> IronCubes(ReadMap map) => map.Intent.IronCubes.Select(cube =>
        Cube(cube.Stamp, cube.MinX, cube.MinZ, RoomFrames.IronSpan, cube.Layer));

    private static IEnumerable<Piece> WoolSpawns(ReadMap map) => (map.Intent.Wools ?? []).Select(wool =>
    {
        var room = RoomPieces.FrameOf(map, wool);
        var colour = TeamColours.SlugOf(wool, map.Intent.Teams);
        var authored = (map.Intent.Wools ?? []).FirstOrDefault(other => wool.Stamp.Image != 0 && other.Stamp.Unit == wool.Stamp.Unit && other.Stamp.Image == 0) ?? wool;
        var (pad, form) = Formed(map, StandardPieces.WoolSpawn, new Frame(room.Pad.Footprint.Centre),
            new Frame(RoomPieces.FrameOf(map, authored).Pad.Footprint.Centre), colour, wool.Stamp.Image);
        var chests = StampSwitches.On(wool.StampsOff, StampSwitches.Loot) ? RoomHouse.Interior(wool.House, room, out _).Chests : [];
        var stacks = chests.Select(chest => new Frame(pad.ToLocal((chest.X, chest.Z)), chest.Facing.NorthOnto().Then(pad.Turn.Inverse()))).ToList();
        if (form is not null) CheckUnderChests(map, form, stacks);
        return Within(PieceKinds.WoolSpawn, wool.Stamp, pad, new WoolSpawnSettings(new PadSettings(room.Pad.Size, colour, form), stacks,
            map.Options.Loadouts.Of(ChestLoadouts.WoolLower), map.Options.Loadouts.Of(ChestLoadouts.WoolUpper)));
    });

    private static void CheckUnderChests(ReadMap map, StatedForm form, IReadOnlyList<Frame> stacks)
    {
        var blocks = form.Recipe.Blocks.Where(row => row.Id != Blocks.Air).ToList();
        var over = ColumnRect.Around(blocks.Select(row => new Column(row.At.X, row.At.Z)));
        foreach (var chest in stacks.Select(stack => stack.Origin).Where(over.Contains))
            if (!blocks.Any(row => row.At.X == chest.X && row.At.Z == chest.Z && row.At.Y == 0 && Blocks.Is(row.Id, row.Data, BlockTag.Full)))
                throw new DressingParseException($"piece '{map.Options.Pieces.OfType<ObjectPiece>().First(piece => piece.For == StandardPieces.WoolSpawn).Id}'",
                    "recipe", $"holds no full block at {chest.X}, 0, {chest.Z}, where a chest stands");
    }

    private static IEnumerable<Piece> SpawnPoints(ReadMap map) => map.Intent.Spawns.Select(spawn =>
    {
        var pad = RoomFraming.SpawnRoom(spawn, map.Options.Shells.Spawn?.Style).Frame.Pad;
        var colour = TeamColours.SlugOf(spawn.Team, map.Intent.Teams);
        var authored = map.Intent.Spawns.FirstOrDefault(other => spawn.Stamp.Image != 0 && other.Stamp.Unit == spawn.Stamp.Unit && other.Stamp.Image == 0) ?? spawn;
        var authoredPad = RoomFraming.SpawnRoom(authored, map.Options.Shells.Spawn?.Style).Frame.Pad;
        var (frame, form) = Formed(map, StandardPieces.SpawnPoint, new Frame(pad.Footprint.Centre), new Frame(authoredPad.Footprint.Centre), colour, spawn.Stamp.Image);
        return Within(PieceKinds.SpawnPoint, spawn.Stamp, frame, new PadSettings(pad.Size, colour, form));
    });

    private static IEnumerable<Piece> WoolMonuments(ReadMap map) => map.Intent.Spawns.SelectMany(spawn =>
        MonumentSeats.Of(spawn, map.Intent.Spawns, Standing.Stated(map.Intent).CapturedBy(spawn.Team), map.Options.Shells, map.Intent.Symmetry ?? Fold.None)
            .Select(held => new Piece(new PieceId(PieceKinds.WoolMonument, $"{spawn.Stamp.Unit}:{held.Index}", spawn.Stamp.Image),
                new Placement(new Frame((held.Cell.X, held.Cell.Z), held.Back.NorthOnto()), Height.OnGround),
                held.Seated ? spawn.Stamp.For(PieceKinds.House) : null, Settings: new WoolMonumentSettings(TeamColours.SlugOf(held.Wool, map.Intent.Teams)))));

    private static IEnumerable<Piece> Chests(ReadMap map) => map.Intent.Chests.Select(chest =>
        new Piece(chest.Stamp, new Placement(new Frame((chest.X, chest.Z), chest.Faces().NorthOnto()), chest.Height ?? Height.OnGround),
            Settings: new ChestSettings(map.Options.Loadouts.Of(ChestLoadouts.Defense), chest.Layer)));

    private static IEnumerable<Piece> RedstoneLines(ReadMap map) => map.Intent.RedstoneLines.Select(line =>
        Line(line.Stamp, (line.X1, line.Z1), (line.X2, line.Z2), line.Layer));

    private static IEnumerable<Piece> RoomLines(ReadMap map) => WoolLines.Of(map).Select(line =>
        Line(line.Id, line.Row.At(0), line.Row.At(line.Row.Area - 1), line.Wool.Layer, line.Wool.Stamp.For(PieceKinds.House)));

    private static Piece Line(PieceId id, Column from, Column to, string? layer, PieceId? room = null)
    {
        var frame = new Frame(ColumnRect.Around([from, to]).Centre);
        return new Piece(id, new Placement(frame, new Height.Local(0)), room,
            Settings: new LineSettings(frame.ToLocal(from), frame.ToLocal(to), layer));
    }

    private static IEnumerable<Piece> Outline(ReadMap map) =>
        map.Intent.Build is { Water: false } build && build.Areas.SelectMany(area => area.Cells()).ToList() is { Count: > 0 } cells
            ? [new Piece(OutlineRecipe.Piece,
                new Placement(new Frame(ColumnRect.Around(cells).Centre), new Height.Absolute(OutlineRecipe.Course)), Settings: build)]
            : [];

    private static IEnumerable<Piece> ZoneWater(ReadMap map) =>
        map.Intent.Build is { Water: true } build && build.Areas.SelectMany(area => area.Cells()).ToList() is { Count: > 0 } cells
            ? [new Piece(ZoneWaterRecipe.Piece,
                new Placement(new Frame(ColumnRect.Around(cells).Centre), new Height.Absolute(ZoneWaterRecipe.Course)), Settings: build)]
            : [];

    private static IEnumerable<Piece> Destroyables(ReadMap map) => Monuments(map).Select(goal =>
    {
        var frame = new Frame(ObjectiveFootprint.AnchorCell(goal.Anchor), map.CarryTo(goal.Stamp.Image).Turn);
        return new Piece(goal.Stamp, new Placement(frame, goal.Height),
            Settings: new DestroyableSettings(goal.Shape!.Parts, goal.Height.OverGround, goal.Layer),
            Material: Blocks.FromMaterial(goal.Counted.Split(';')[0]) is { } counted
                ? Blocks.MaterialOf(new BlockState(counted.Id, counted.Data)) : goal.Counted);
    });

    private static IEnumerable<Piece> DestroyableChests(ReadMap map) => Monuments(map).Where(goal => goal.Height.OverGround is not null && StampSwitches.On(goal.StampsOff, StampSwitches.Loot))
        .Select(goal => DefenceChest(map, goal.Stamp, FootprintOf(goal), goal.Layer));

    private static IEnumerable<Piece> Cores(ReadMap map) => (map.Intent.Cores ?? []).Where(core => core.Shape is not null).Select(core =>
    {
        var frame = new Frame(ObjectiveFootprint.AnchorCell(core.Anchor), map.CarryTo(core.Stamp.Image).Turn);
        return new Piece(core.Stamp, new Placement(frame, core.Height), Settings: new CoreSettings(core.Shape!.Parts, core.Layer));
    });

    private static IEnumerable<Piece> CoreChests(ReadMap map) => (map.Intent.Cores ?? []).Where(core => core.Height.OverGround is not null && StampSwitches.On(core.StampsOff, StampSwitches.Loot))
        .Select(core => DefenceChest(map, core.Stamp, FootprintOf(core), core.Layer));

    private static IEnumerable<Piece> ControlPoints(ReadMap map) => (map.Intent.ControlPoints ?? []).Select(point =>
        new Piece(point.Stamp, new Placement(new Frame(ObjectiveFootprint.AnchorCell(point.Anchor)), Flush),
            Settings: new ControlPointSettings(point.PadSize, point.Shape, point.Layer)));

    private static IEnumerable<Piece> FlagPosts(ReadMap map) => (map.Intent.Flags ?? []).SelectMany(flag => flag.Posts.Select(post =>
        new Piece(post.Stamp, new Placement(new Frame(Column.Holding(post.At.X, post.At.Z)), Height.OnGround),
            Settings: new BannerSettings(flag.BannerColor(map.Intent.Teams), post.Turn, post.Layer,
                flag.Patterns, map.CarryTo(post.Stamp.Image).Turn.Reflects()))));

    private static IEnumerable<Piece> WoolMarkers(ReadMap map) => Markers(map, (map.Intent.Wools ?? []).Select(wool =>
        new MarkedGoal(wool.Stamp, wool.StampsOff, RoomPieces.FrameOf(map, wool).Footprint, TeamColours.SlugOf(wool, map.Intent.Teams), wool.Stamp.For(PieceKinds.House), wool.MarkerHeight, wool.Layer)));

    private static IEnumerable<Piece> DestroyableMarkers(ReadMap map) => Markers(map, Monuments(map).Select(goal =>
        new MarkedGoal(goal.Stamp, goal.StampsOff, FootprintOf(goal), TeamColours.SlugOf(goal.Owner, map.Intent.Teams), goal.Stamp, goal.MarkerHeight, goal.Layer)));

    private static IEnumerable<Piece> CoreMarkers(ReadMap map) => Markers(map, (map.Intent.Cores ?? []).Select(core =>
        new MarkedGoal(core.Stamp, core.StampsOff, FootprintOf(core), TeamColours.SlugOf(core.Owner, map.Intent.Teams), core.Stamp, core.MarkerHeight, core.Layer)));

    private static IEnumerable<Piece> ControlPointMarkers(ReadMap map) => Markers(map, (map.Intent.ControlPoints ?? []).Select(point =>
        new MarkedGoal(point.Stamp, point.StampsOff, ObjectiveFootprint.Anchored(point.Anchor, ObjectiveFootprint.ControlPoint(point.PadSize)), ObjectiveDefaults.ControlPointColor, point.Stamp, point.MarkerHeight, point.Layer)));

    private static IEnumerable<Piece> Spawners(ReadMap map) => (map.Intent.Spawners ?? []).SelectMany((spawner, index) =>
        SpawnPad.Marking(new Pt(spawner.X, 0, spawner.Z)) is { } pad
            ? new[]
            {
                new Piece(SpawnerPiece(spawner, index), new Placement(new Frame(pad.Footprint.Centre), PadCourse(spawner.Height)),
                    Settings: new SpawnerSettings(pad.Size),
                    Material: Blocks.FromMaterial(spawner.Pad) is { } block ? Blocks.MaterialOf(block) : null),
            }
            : []);

    private static PieceId SpawnerPiece(SpawnerIntent spawner, int index) =>
        new(PieceKinds.Spawner, spawner.Id is { Length: > 0 } id ? id : $"{index}", 0);

    private static Height PadCourse(Height? drop) => drop switch
    {
        Height.Absolute at => new Height.Absolute(at.Y - 1),
        Height.Area over => new Height.Area(over.Difference - 1),
        _ => Flush,
    };

    private static IEnumerable<Piece> KeeperPieces(ReadMap map) => Keepers.Of(map.Intent,
            spawn => RoomFraming.SpawnRoom(spawn, map.Options.Shells.Spawn?.Style).Frame.Pad.Footprint.Centre is var (x, z) ? new Pt(x, 0, z) : default,
            spawn => spawn.Protection.Count > 0 ? spawn.Protection : [(Rectangle)RoomFrames.Default(spawn.Point.X, spawn.Point.Z)])
        .Select(stand => new Piece(stand.Id,
            new Placement(new Frame(Column.Holding(stand.X, stand.Z)), stand.Keeper.Height ?? Height.OnGround),
            stand.Spawn?.Stamp.For(PieceKinds.House), Settings: new KeeperSettings()));

    private static IEnumerable<Piece> ScoreBoxes(ReadMap map) => (map.Intent.ScoreBoxes ?? []).Where(score => score.Box.Size.IsSolid).Select(score =>
        new Piece(score.Stamp,
            new Placement(Frame.OfSide(score.Box.Footprint, SideWords.OfWord(score.Door) ?? Side.South), new Height.Absolute(score.Box.MinY)), Settings: score));

    private static IEnumerable<Piece> Observer(ReadMap map) => map.Intent.Observer is { } observer
        ? [new Piece(ObserverRecipe.Piece, new Placement(new Frame(ObjectiveFootprint.AnchorCell(observer.Point)),
            observer.Height ?? Height.OnGround), Settings: observer)]
        : [];

    private static readonly Placement Everywhere = new(default, Height.OnGround);

    private static readonly Height Flush = new Height.Area(-1);

    private static Piece Cube(PieceId id, int minX, int minZ, int size, string? layer, PieceId? parent = null) =>
        new(id, new Placement(new Frame(ColumnRect.FromSize(minX, minZ, size, size).Centre), Height.OnGround), parent, Settings: new CubeSettings(size, layer));

    private static Piece Within(string word, PieceId room, Frame pad, object settings) =>
        new(new PieceId(word, room.Unit, room.Image), new Placement(pad, Flush), room.For(PieceKinds.House), Settings: settings);

    private static IEnumerable<DestroyableIntent> Monuments(ReadMap map) => (map.Intent.Destroyables ?? []).Where(goal => goal.Shape is not null);

    private static ColumnRect FootprintOf(DestroyableIntent goal) => goal.Footprint;

    private static ColumnRect FootprintOf(CoreIntent core) => core.Footprint;

    private static Frame GoalFrame(ReadMap map, PieceId goal, ColumnRect footprint) =>
        new(map.Fold.Middle(footprint, goal.Image), map.CarryTo(goal.Image).Turn);

    private static Piece DefenceChest(ReadMap map, PieceId goal, ColumnRect footprint, string? layer)
    {
        var frame = GoalFrame(map, goal, footprint);
        return new Piece(goal.For(PieceKinds.Chest),
            new Placement(frame with { Turn = Side.South.Turned(frame.Turn).NorthOnto() }, Height.OnGround), goal,
            Settings: new ChestSettings(map.Options.Loadouts.Of(ChestLoadouts.Defense), layer));
    }

    private readonly record struct MarkedGoal(PieceId Goal, string[]? Off, ColumnRect Footprint, string Colour, PieceId Parent, Height? Stated, string? Layer);

    private static (Frame Frame, StatedForm? Form) Formed(ReadMap map, string word, Frame frame, Frame authored, string colour, int image) =>
        map.Options.Pieces.OfType<ObjectPiece>().FirstOrDefault(piece => piece.For == word) is { } own
            ? (PlacedPieces.Copies(own, authored, map.Fold).ElementAt(image),
               new StatedForm(own.Blocks!, own.Paint, TeamColours.Dyed(Blocks.Wool, colour).Data))
            : (frame, null);

    private static IEnumerable<Piece> Markers(ReadMap map, IEnumerable<MarkedGoal> marked)
    {
        var goals = marked.ToList();
        return goals.Where(goal => StampSwitches.On(goal.Off, StampSwitches.Marker)).Select(goal =>
        {
            var marker = MarkerSeat.Over(goal.Footprint);
            var authored = goals.Where(other => goal.Goal.Image != 0 && other.Goal.Unit == goal.Goal.Unit && other.Goal.Image == 0).Select(other => other.Footprint).DefaultIfEmpty(goal.Footprint).First();
            var (frame, form) = Formed(map, StandardPieces.GoalMarker, new Frame(marker.Middle), new Frame(MarkerSeat.Over(authored).Middle), goal.Colour, goal.Goal.Image);
            return new Piece(goal.Goal.For(PieceKinds.Marker), new Placement(frame, goal.Stated ?? new Height.Area(BuildCeiling.OverGround + BuildCeiling.MarkerOver)),
                goal.Parent, Settings: new MarkerSettings(goal.Colour, marker.Width, marker.Depth, goal.Stated is not null, goal.Layer, form));
        });
    }
}
