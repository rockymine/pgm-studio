using PgmStudio.Build.Recipes.Outlines;
using PgmStudio.Build;
using PgmStudio.Criteria;
using PgmStudio.Measures;
using PgmStudio.Build.Builder;
using PgmStudio.Vocabulary;
using PgmStudio.Analysis.Playability;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Lay;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>The world a layout with an enclosure builds: the hall's air over the floor, the void open to y 0, the
/// surround and the roof solid round them, and no finding of the ground or of the void under the roof.</summary>
public sealed class EnclosureWorldTests
{
    // A lane 9 wide whose top is 8, entered through its edge along z 20, under land 12 thick on a half-turn board.
    private const string Board = """
    {
      "layers": [{ "id": "ground", "base_y": 0, "layout": {
        "shapes": [
          { "id": "land", "type": "polygon", "operation": "add", "floor": 0, "height": 12,
            "vertices": [[-30, 4], [30, 4], [30, 70], [-30, 70]] },
          { "id": "lane", "type": "polygon", "operation": "enclose", "floor": 0, "height": 8,
            "vertices": [[-4, 20], [5, 20], [5, 50], [-4, 50]], "entries": [{ "edge": 0, "width": 5 }] }
        ],
        "groups": []
      } }]
    }
    """;

    private static readonly MapIntent Turned = new() { Symmetry = new Fold(FoldMode.Rot180) };

    private static BuiltWorld Grounded(string board) => StagedWorld.At(WorldBuilder.Build(board, Turned), board, BuildStages.Ground);

    [Test]
    public async Task The_hall_is_air_over_its_floor_and_its_void_is_open_to_the_bottom()
    {
        var built = Grounded(Board);
        var world = built.World;

        await Assert.That(built.Enclosures!.Count).IsEqualTo(2);
        foreach (var enclosure in built.Enclosures)
        {
            foreach (var (cell, top) in enclosure.Floor)
            {
                await Assert.That(world.GetBlock(cell.X, top - 1, cell.Z).Id).IsNotEqualTo(Blocks.Air);
                for (var y = top; y < enclosure.RoofY; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsEqualTo(Blocks.Air);
                await Assert.That(world.GetBlock(cell.X, enclosure.RoofY, cell.Z).Id).IsNotEqualTo(Blocks.Air);
            }
            foreach (var cell in enclosure.Void)
                for (var y = 0; y < enclosure.RoofY; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsEqualTo(Blocks.Air);
            foreach (var cell in enclosure.Fill.Concat(enclosure.Bedrock))
                for (var y = 0; y <= enclosure.RoofY; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsNotEqualTo(Blocks.Air);
            foreach (var entry in enclosure.Entries)
                foreach (var (cell, top) in entry.Passage)
                    for (var y = top; y < enclosure.RoofY; y++)
                        await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id == Blocks.Air).IsEqualTo(y < entry.LipFloorY);
        }
    }

    [Test]
    public async Task The_ground_stages_and_the_void_under_the_roof_raise_no_finding()
    {
        var built = Grounded(Board);

        await Assert.That(WorldBuilder.Build(Board, Turned).Declines.Where(finding => finding.Stage == BuildStages.Ground).Select(finding => finding.Message)).IsEmpty();
        await Assert.That(Of(built, GroundCriteria.GroundMarkedOverVoid).Select(finding => finding.Message)).IsEmpty();
        await Assert.That(Of(built, GroundCriteria.BedrockUnderGround).Select(finding => finding.Message)).IsEmpty();
    }

    [Test]
    public async Task Ground_over_the_void_outside_an_enclosure_is_still_named()
    {
        var floating = Board.Replace("\"groups\": []", "\"groups\": []\n } }, { \"id\": \"isle\", \"base_y\": 40, \"layout\": { \"shapes\": ["
            + "{ \"id\": \"deck\", \"type\": \"polygon\", \"operation\": \"add\", \"floor\": 0, \"height\": 2, "
            + "\"vertices\": [[40, 40], [44, 40], [44, 44], [40, 44]] }], \"groups\": []");
        var built = Grounded(floating);

        await Assert.That(Of(built, GroundCriteria.GroundMarkedOverVoid).Select(finding => finding.Key))
            .IsEquivalentTo([EditZoneRules.UnmarkedIsland]);
    }

    [Test]
    public async Task The_built_board_hands_its_entry_plates_to_the_criteria()
    {
        var built = WorldBuilder.Build(Board.Replace("\"width\": 5", "\"width\": 5, \"rise\": 4"), Turned);
        var plate = built.Regions![PlayRegions.EntryPlate];

        foreach (var cell in built.Enclosures!.SelectMany(enclosure => enclosure.Entries).SelectMany(entry => entry.Place.Keys))
            await Assert.That(plate.Contains(cell.X, cell.Z)).IsTrue();
        await Assert.That(plate.Count).IsGreaterThan(0);
    }

    // A wall across the lane at z 30 and a chest at (0, 35), stated on the layer named, or on none.
    private static MapIntent Structures(string? layer) => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Walls = [new WallStructure([[-4, 30], [5, 30]], 5, new PieceId("wall", "w", 0), Layer: layer)],
            Chests = [new ChestMarker(0, 35, 180, new PieceId("chest", "c", 0), Layer: layer)],
    };

    [Test]
    public async Task Each_part_of_an_enclosure_is_a_stage_naming_its_piece_and_the_part()
    {
        var built = WorldBuilder.Build(Board, Turned);
        var lane = built.Enclosures!.Single(enclosure => enclosure.Floor.ContainsKey((0, 30)));

        await Assert.That(lane.Drawn.Kind).IsEqualTo(PieceKinds.Enclosure);
        var parts = SketchRasterizer.GroundHistory(Board).Where(move => move.Maker?.Unit == lane.Id).Select(move => move.Part!).ToList();
        await Assert.That(parts).IsEquivalentTo(lane.Laid);
    }

    [Test]
    public async Task A_stage_names_an_enclosure_once_its_last_part_is_laid()
    {
        var built = WorldBuilder.Build(Board, Turned);
        var parts = SketchRasterizer.GroundHistory(Board).Where(move => move.Part is not null).Select(move => move.Name).ToList();
        var at = parts.ConvertAll(stage => StagedWorld.At(built, Board, stage).Enclosures!.Count);

        await Assert.That(StagedWorld.At(built, Board, "shapes").Enclosures!).IsEmpty();
        await Assert.That(at.SkipLast(1).All(count => count == 0)).IsTrue();
        await Assert.That(at[^1]).IsEqualTo(built.Enclosures!.Count);
    }

    [Test]
    public async Task A_chest_stating_a_course_stands_at_it_on_both_images()
    {
        var intent = new MapIntent
        {
            Symmetry = new Fold(FoldMode.Rot180),
            Chests = [new ChestMarker(0, 35, Height: new Height.Absolute(40))],
        };

        var built = WorldBuilder.Build(Board, SymmetryExpander.Expand(intent));

        await Assert.That(built.Intent.Chests.Count).IsEqualTo(2);
        foreach (var chest in built.Intent.Chests)
            await Assert.That(built.World.GetBlock(chest.X, 40, chest.Z).Id).IsEqualTo(Blocks.Chest);
    }

    [Test]
    public async Task A_wall_and_a_chest_on_the_halls_layer_stand_on_its_floor_under_the_roof()
    {
        var probe = WorldBuilder.Build(Board, Turned);
        var lane = probe.Enclosures!.Single(enclosure => enclosure.Floor.ContainsKey((0, 30)));
        var built = WorldBuilder.Build(Board, Structures(lane.PartsLayer));
        var world = built.World;
        var floor = lane.Floor[(0, 30)];

        for (var y = floor; y < floor + RoomFrames.WallCourses; y++)
            await Assert.That(world.GetBlock(0, y, 30).Id).IsEqualTo(Blocks.Bedrock);
        for (var y = floor + RoomFrames.WallCourses; y < lane.RoofY; y++)
            await Assert.That(world.GetBlock(0, y, 30).Id).IsEqualTo(Blocks.Air);
        await Assert.That(world.GetBlock(0, lane.Floor[(0, 35)], 35).Id).IsEqualTo(Blocks.Chest);
    }

    [Test]
    public async Task A_wall_naming_no_layer_stands_on_the_ground_over_the_roof_and_leaves_the_hall_open()
    {
        var probe = WorldBuilder.Build(Board, Turned);
        var lane = probe.Enclosures!.Single(enclosure => enclosure.Floor.ContainsKey((0, 30)));
        var built = WorldBuilder.Build(Board, Structures(null));
        var world = built.World;

        for (var y = lane.Floor[(0, 30)]; y < lane.RoofY; y++)
            await Assert.That(world.GetBlock(0, y, 30).Id).IsEqualTo(Blocks.Air);
        var over = built.Surface[(0, 30)];
        await Assert.That(world.GetBlock(0, over + RoomFrames.WallCourses - 1, 30).Id).IsEqualTo(Blocks.Bedrock);
        await Assert.That(world.GetBlock(0, over + RoomFrames.WallCourses, 30).Id).IsEqualTo(Blocks.Air);
    }

    // A red wool room at the lane's +z end, x -8..9 and z 50..60, its door on the lane, on the hall's floor.
    private static readonly WoolIntent HallEndWool = new()
    {
        Id = "wool-red", Owner = "red", Color = "red", Layer = "enclosure lane",
        Spawn = WoolSpawnIntent.At(new Pt(0, 9, 55)), Protection = [new PgmStudio.Geom.Rectangle(-8, 50, 9, 60)],
        Doors = [StatedDoor.Centred(Side.North)],
    };

    private static MapIntent HallEnd => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Wools = [HallEndWool],
    };

    private static readonly Column[] RoomCells =
        [.. Enumerable.Range(-8, 17).SelectMany(x => Enumerable.Range(50, 10).Select(z => (x, z)))];

    [Test]
    public async Task A_wool_room_at_a_halls_end_is_floored_with_it_under_a_roof_on_its_shell_and_no_void_round_it()
    {
        var built = WorldBuilder.Build(Board, HallEnd);
        var lane = built.Enclosures!.First(enclosure => enclosure.Floor.ContainsKey((0, 30)));
        var clearance = RoomFraming.ShellClearance(HallEndWool, RoomShells.BuiltIn.Wool!.Style);
        var near = RoomCells.SelectMany(cell => Enumerable.Range(-3, 7).SelectMany(dx => Enumerable.Range(-3, 7)
            .Select(dz => cell.Shifted(dx, dz)))).ToHashSet();

        await Assert.That(clearance).IsEqualTo(EnclosureLimits.ShellClearance.Lowest).Because("the default is the shipped shell's");
        foreach (var cell in RoomCells)
        {
            await Assert.That(lane.Floor[cell]).IsEqualTo(lane.Floor[(0, 30)]);
            await Assert.That(lane.RoofYAt(cell)).IsEqualTo(lane.Floor[cell] + clearance);
            await Assert.That(built.World.GetBlock(cell.X, lane.RoofYAt(cell), cell.Z).Id).IsEqualTo(Blocks.Bedrock);
        }
        await Assert.That(lane.RoofYAt((0, 55))).IsLessThan(lane.RoofY);
        await Assert.That(RoomCells.Count(cell => built.World.GetBlock(cell.X, lane.RoofYAt(cell) - 1, cell.Z).Id != Blocks.Air))
            .IsGreaterThan(0).Because("the slab lies on the shell's top course");
        await Assert.That(lane.Void.Where(near.Contains)).IsEmpty();
        await Assert.That(lane.Fill.Contains((0, 60)) && lane.Fill.Contains((-9, 55))).IsTrue()
            .Because("the fill stands flush behind and beside the room");
        await Assert.That(Rules(Of(built, EnclosureCriteria.EnclosureInBedrock)))
            .DoesNotContain(LayoutRules.EnclosureNotBedrock);
    }

    [Test]
    public async Task An_added_void_behind_a_hall_end_room_brings_the_void_back_there()
    {
        var voided = Board.Replace("\"entries\": [{ \"edge\": 0, \"width\": 5 }]",
            "\"entries\": [{ \"edge\": 0, \"width\": 5 }], \"added_void\": [[[-8, 60], [9, 60], [9, 63], [-8, 63]]]");
        var lane = WorldBuilder.Build(voided, HallEnd).Enclosures!
            .First(enclosure => enclosure.Floor.ContainsKey((0, 30)));

        await Assert.That(lane.Void.Contains((0, 61))).IsTrue();
        await Assert.That(lane.Void.Contains((-10, 55))).IsFalse();
    }

    [Test]
    public async Task A_wool_room_naming_no_hall_is_not_part_of_the_enclosure()
    {
        var lane = WorldBuilder.Build(Board, HallEnd with { Wools = [HallEndWool with { Layer = null }] })
            .Enclosures!.First(enclosure => enclosure.Floor.ContainsKey((0, 30)));

        await Assert.That(lane.Floor.ContainsKey((0, 55))).IsFalse();
    }

    private static List<Finding> Of(BuiltWorld built, Criterion asked) =>
        [.. MapCriteria.Failing(MapWalk.Built(built, null)).Where(finding => finding.Name == asked.Name)];

    private static string[] Rules(IEnumerable<Finding> findings) => [.. findings.Select(finding => finding.Key)];

    [Test]
    public async Task The_ring_and_the_roof_slab_are_bedrock_under_the_paint_and_the_lane_stands_on_the_bedrock_course()
    {
        var built = WorldBuilder.Build(Board, Turned);
        var world = built.World;

        foreach (var enclosure in built.Enclosures!)
        {
            foreach (var cell in enclosure.Bedrock)
                for (var y = 0; y < enclosure.RoofY; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsEqualTo(Blocks.Bedrock);
            foreach (var cell in enclosure.Roofed)
            {
                await Assert.That(world.GetBlock(cell.X, enclosure.RoofY, cell.Z).Id).IsEqualTo(Blocks.Bedrock);
                await Assert.That(world.GetBlock(cell.X, enclosure.RoofY + 1, cell.Z).Id is Blocks.Air or Blocks.Bedrock).IsFalse();
            }
            foreach (var cell in enclosure.Fill)
                for (var y = 1; y < enclosure.RoofY; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id is Blocks.Air or Blocks.Bedrock).IsFalse();
            foreach (var (cell, top) in enclosure.Floor)
            {
                await Assert.That(world.GetBlock(cell.X, 0, cell.Z).Id).IsEqualTo(Blocks.Bedrock);
                for (var y = 1; y < top; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id is Blocks.Air or Blocks.Bedrock).IsFalse();
            }
        }
        var structures = built.Provenance.Steps.Where(step => step.Stage == BuildStages.GamePieces).SelectMany(step => step.Columns).ToHashSet();
        await Assert.That(built.Enclosures.SelectMany(enclosure => enclosure.Roofed).All(structures.Contains)).IsTrue();
    }

    // The lane themed with a lining: stone, one course of team clay at y 4, and walls on every face.
    private static readonly string Lined = Board
        .Replace("\"layers\"", """
        "themes": {"lining":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1,"data":0}},
           {"id":"wall","material":{"kind":"banded","axis":"height","from":4,"beyond":{"kind":"solid","id":1,"data":0},"stack":{"ending":"handOver","bands":[{"material":{"kind":"teamTint","blockId":159,"neutral":{"kind":"solid","id":159,"data":9}},"thickness":1}]}},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":1},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":1},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]}},
        "layers"
        """)
        .Replace("\"operation\": \"enclose\",", "\"operation\": \"enclose\", \"theme\": \"lining\",");

    [Test]
    public async Task The_enclosing_shapes_theme_lines_the_hall_through_its_wall_and_fills_the_rest()
    {
        var built = WorldBuilder.Build(Lined, Turned);
        var world = built.World;

        foreach (var enclosure in built.Enclosures!)
        {
            var lining = enclosure.Fill.Where(cell => enclosure.Void.Any(beside => Math.Abs(beside.X - cell.X) + Math.Abs(beside.Z - cell.Z) == 1)).ToList();
            var surround = enclosure.Fill.Concat(enclosure.Bedrock).ToHashSet();
            var behind = enclosure.Fill.Where(cell => Enumerable.Range(-1, 3).All(dx => Enumerable.Range(-1, 3)
                .All(dz => surround.Contains((cell.X + dx, cell.Z + dz))))).ToList();
            await Assert.That(lining.Count).IsGreaterThan(0);
            await Assert.That(behind.Count).IsGreaterThan(0);
            foreach (var cell in lining)
            {
                await Assert.That(world.GetBlock(cell.X, 4, cell.Z)).IsEqualTo((Blocks.StainedClay, 9));
                await Assert.That(world.GetBlock(cell.X, 3, cell.Z)).IsEqualTo((Blocks.Stone, 0));
                await Assert.That(world.GetBlock(cell.X, enclosure.RoofY - 1, cell.Z)).IsEqualTo((Blocks.Stone, 0));
            }
            foreach (var cell in behind)
                await Assert.That(world.GetBlock(cell.X, 4, cell.Z)).IsEqualTo((Blocks.Stone, 0));
        }
    }

    // The land in grass under snow and the lane lined in polished andesite, with the land at a height of its own.
    private static string Finished(int landHeight) => Board
        .Replace("\"layers\"", """
        "themes": {"turf":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1}},
           {"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":1},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]},
         "lining":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":1}},
           {"id":"wall","material":{"kind":"solid","id":1},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":1,"data":6},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":1},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]}},
        "paint": [{ "id": "snow", "material": { "kind": "solid", "id": 78, "data": 2 },
                   "masks": [{ "kind": "blocks", "blocks": ["air"] }, { "kind": "blocks", "of": "ground", "side": "below" }] }],
        "layers"
        """)
        .Replace("\"height\": 12,", $"\"height\": {landHeight}, \"theme\": \"turf\",")
        .Replace("\"operation\": \"enclose\",", "\"operation\": \"enclose\", \"theme\": \"lining\",");

    // Every column the enclosure's floor, fill and bedrock ring stand in, which the roof covers.
    private static IEnumerable<Column> Covered(Enclosure enclosure) =>
        enclosure.Floor.Keys.Concat(enclosure.Fill).Concat(enclosure.Bedrock);

    [Test]
    public async Task The_ground_over_the_roof_is_claimed_as_ground_and_takes_its_snow()
    {
        var built = WorldBuilder.Build(Finished(12), Turned);

        foreach (var cell in built.Enclosures!.SelectMany(Covered))
        {
            await Assert.That(built.Provenance.BlockAt(cell.X, built.Surface[cell] - 1, cell.Z)?.Piece.OfTheGround).IsTrue();
            await Assert.That(built.World.GetBlock(cell.X, built.Surface[cell], cell.Z).Id is Blocks.SnowLayer or Blocks.SnowBlock)
                .IsTrue();
            await Assert.That(built.Provenance.BlockAt(cell.X, built.Surface[cell], cell.Z)?.Piece.Kind).IsEqualTo(PieceKinds.Flora);
        }
    }

    [Test]
    public async Task Land_level_with_the_halls_floor_keeps_its_own_paint_over_the_roof()
    {
        var built = WorldBuilder.Build(Finished(8), Turned);

        foreach (var cell in built.Enclosures!.SelectMany(enclosure => enclosure.Floor.Keys))
            await Assert.That(built.World.GetBlock(cell.X, built.Surface[cell] - 1, cell.Z)).IsEqualTo((Blocks.Grass, 0));
    }

    // Boulders of four forms bedded in the cover over the hall, which is one block deep over the slab: each beds one course.
    // Their feet reach the lip of the ground, so the line that keeps a boulder off a face is lifted.
    private static readonly string Bedded = Board
        .Replace("\"height\": 12,", "\"height\": 8,")
        .Replace("\"operation\": \"enclose\",", "\"operation\": \"enclose\", \"cover\": 1,")
        .Replace("\"layers\"", """
        "dressing": { "recipes": {
          "round": { "kind": "boulder", "form": "round", "size": 7 },
          "cairn": { "kind": "boulder", "form": "cairn", "size": 7 },
          "outcrop": { "kind": "boulder", "form": "outcrop", "size": 7 },
          "rough": { "kind": "boulder", "form": "round", "rough": {"share": 0.5}, "size": 6 } },
          "pieces": [
          { "kind": "boulder", "id": "b1", "x": 0, "z": 26, "recipe": "round", "seed": 3 },
          { "kind": "boulder", "id": "b2", "x": 0, "z": 34, "recipe": "cairn", "seed": 4 },
          { "kind": "boulder", "id": "b3", "x": 0, "z": 42, "recipe": "outcrop", "seed": 5 },
          { "kind": "boulder", "id": "b4", "x": 1, "z": 47, "recipe": "rough", "seed": 6 }],
          "placement": [{ "id": "boulder off steep ground", "for": ["boulder"] }] },
        "layers"
        """);

    [Test]
    public async Task A_boulder_bedded_over_the_roof_leaves_the_slab_and_the_ring_bedrock()
    {
        var built = WorldBuilder.Build(Bedded, Turned);

        await Assert.That(built.Dressing.WholeStamps.Count).IsGreaterThan(0);
        await Assert.That(Of(built, EnclosureCriteria.EnclosureInBedrock).Select(finding => finding.Message)).IsEmpty();
        await Assert.That(Of(built, LossCriteria.PieceStandsWhole).Select(finding => finding.Message)).IsEmpty()
            .Because("every form beds one course, which the cover holds");
    }

    private static List<Judgement> VoidClosed(BuiltWorld built) =>
        [.. CriteriaCatalogue.Judge(new Space(built.Provenance, built.World, Regions: built.Regions), EnclosureCriteria.EnclosureVoidOpen).Where(judged => !judged.Met)];

    [Test]
    public async Task A_built_enclosure_raises_nothing()
    {
        var built = WorldBuilder.Build(Board, Turned);

        await Assert.That(Of(built, EnclosureCriteria.EnclosureInBedrock).Select(finding => finding.Message)).IsEmpty();
        await Assert.That(ShownInside(built)).IsEmpty();
        await Assert.That(VoidClosed(built)).IsEmpty();
    }

    [Test]
    public async Task A_flight_is_solid_to_each_tread_and_open_over_it_and_nothing_is_raised()
    {
        var built = WorldBuilder.Build(Board.Replace("\"width\": 5", "\"width\": 5, \"rise\": 4"), Turned);
        var world = built.World;

        foreach (var enclosure in built.Enclosures!)
            foreach (var entry in enclosure.Entries)
            {
                await Assert.That(entry.Flight.Count).IsEqualTo(40);
                foreach (var (cell, top) in entry.Flight)
                {
                    await Assert.That(world.GetBlock(cell.X, top - 1, cell.Z).Id).IsNotEqualTo(Blocks.Air);
                    var ceiling = entry.Passage.ContainsKey(cell) ? entry.LipFloorY : 60;
                    for (var y = top; y < ceiling; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsEqualTo(Blocks.Air);
                }
                foreach (var (cell, top) in entry.Cheeks)
                {
                    await Assert.That(world.GetBlock(cell.X, top - 1, cell.Z).Id).IsNotEqualTo(Blocks.Air);
                    await Assert.That(world.GetBlock(cell.X, top, cell.Z).Id).IsEqualTo(Blocks.Air);
                }
            }
        await Assert.That(built.Declines.Select(finding => finding.Message)).IsEmpty();
        await Assert.That(Of(built, EnclosureCriteria.EnclosureInBedrock).Select(finding => finding.Message)).IsEmpty();
        await Assert.That(ShownInside(built)).IsEmpty();
        await Assert.That(VoidClosed(built)).IsEmpty();
    }

    [Test]
    public async Task A_ring_block_that_is_not_bedrock_and_a_fill_block_that_is_air_are_named()
    {
        var built = WorldBuilder.Build(Board, Turned);
        var enclosure = built.Enclosures![0];
        var ring = enclosure.Bedrock.First();
        built.World.SetBlock(ring.X, enclosure.RoofY - 2, ring.Z, Blocks.Stone);
        var fill = enclosure.Fill.First();
        built.World.SetBlock(fill.X, enclosure.RoofY - 2, fill.Z, Blocks.Air);

        var findings = Of(built, EnclosureCriteria.EnclosureInBedrock).ToList();

        await Assert.That(Rules(findings)).IsEquivalentTo([LayoutRules.EnclosureNotBedrock]);
        await Assert.That(findings[0].Message).Contains("1 block of its ring and roof slab without bedrock and 1 block of its fill open");
    }

    [Test]
    public async Task Bedrock_against_the_hall_and_a_slab_with_nothing_over_it_face_the_air()
    {
        var built = WorldBuilder.Build(Board, Turned);
        var enclosure = built.Enclosures![0];
        var hall = enclosure.Hall.ToHashSet();
        var against = enclosure.Fill.First(cell => hall.Contains((cell.X + 1, cell.Z)) || hall.Contains((cell.X - 1, cell.Z)));
        await Assert.That(Shown(built)).DoesNotContain((against.X, enclosure.RoofY - 1, against.Z));
        built.World.SetBlock(against.X, enclosure.RoofY - 1, against.Z, Blocks.Bedrock);
        await Assert.That(Shown(built)).Contains((against.X, enclosure.RoofY - 1, against.Z));

        var bare = WorldBuilder.Build(Board, Turned);
        var roofed = bare.Enclosures![0].Roofed.First();
        for (var y = bare.Enclosures[0].RoofY + 1; y < 60; y++) bare.World.SetBlock(roofed.X, y, roofed.Z, Blocks.Air);
        await Assert.That(Shown(bare)).Contains((roofed.X, bare.Enclosures[0].RoofY, roofed.Z));
    }

    private static IReadOnlyList<BlockPlace> Shown(BuiltWorld built) =>
        CriteriaCatalogue.Judge(new Space(built.Provenance, built.World), BlockCriteria.BedrockHidden).Single().Where;

    // Without the outer side of the ring and the edge of the slab over an entry's opening.
    private static IEnumerable<BlockPlace> ShownInside(BuiltWorld built) =>
        Shown(built).Where(block => built.Enclosures!.All(enclosure => !enclosure.Bedrock.Contains((block.X, block.Z))
            && (block.Y != enclosure.RoofYAt((block.X, block.Z)) || built.World.GetBlock(block.X, block.Y + 1, block.Z).Id == Blocks.Air)));

    [Test]
    public async Task A_block_in_the_void_is_named_and_so_is_an_enclosure_with_no_void()
    {
        var built = WorldBuilder.Build(Board, Turned);
        var enclosure = built.Enclosures![0];
        var open = enclosure.Void.First();
        built.World.SetBlock(open.X, 5, open.Z, Blocks.Stone);

        var blocked = VoidClosed(built).Single();
        await Assert.That(blocked.Where).IsEquivalentTo(new BlockPlace[] { (open.X, 5, open.Z) });
        await Assert.That(blocked.Measured).IsEqualTo(1);

        var entered = Board.Replace("\"entries\": [{ \"edge\": 0, \"width\": 5 }]",
            "\"entries\": [{ \"edge\": 0, \"width\": 5 }, { \"edge\": 1, \"width\": 5 }, { \"edge\": 2, \"width\": 5 }, { \"edge\": 3, \"width\": 5 }]");
        var closed = WorldBuilder.Build(entered, Turned);
        await Assert.That(closed.Enclosures![0].Void.Count).IsEqualTo(0);
        await Assert.That(VoidClosed(closed).Single().Says).IsEqualTo("no void beside its floor");
    }

    // The lane with void added past its entry beside the passage (x 3..7, z 6..19), held back east of it
    // (x 5..7, z 30..34), and two openings west through the surround (x -13..-8, z 26..30 and z 38..42) with a
    // core between them (x -13..-10, z 34).
    private static readonly string Stated = Board.Replace("\"entries\": [{ \"edge\": 0, \"width\": 5 }]", """
        "entries": [{ "edge": 0, "width": 5, "rise": 4 }],
        "added_void": [[[3, 6], [8, 6], [8, 20], [3, 20]]],
        "no_void": [[[5, 30], [8, 30], [8, 35], [5, 35]]],
        "openings": [[[-13, 26], [-7, 26], [-7, 31], [-13, 31]], [[-13, 38], [-7, 38], [-7, 43], [-13, 43]]],
        "cores": [[[-13, 34], [-9, 34], [-9, 35], [-13, 35]]]
        """);

    [Test]
    public async Task Added_void_and_openings_are_open_to_y_0_and_nothing_is_raised()
    {
        var built = WorldBuilder.Build(Stated, Turned);
        var world = built.World;

        foreach (var enclosure in built.Enclosures!)
        {
            var lips = enclosure.Entries.SelectMany(entry => entry.Lip.Select(cell => (cell, entry.LipFloorY))).ToDictionary(lip => lip.cell, lip => lip.LipFloorY);
            await Assert.That(enclosure.Open.Count).IsGreaterThan(0);
            foreach (var cell in enclosure.Void)
            {
                var ceiling = enclosure.Open.Contains(cell) ? 60 : lips.GetValueOrDefault(cell, enclosure.RoofY);
                for (var y = 0; y < ceiling; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsEqualTo(Blocks.Air);
            }
            foreach (var cell in enclosure.Bedrock)
                for (var y = 0; y < enclosure.RoofY; y++) await Assert.That(world.GetBlock(cell.X, y, cell.Z).Id).IsEqualTo(Blocks.Bedrock);
        }
        await Assert.That(built.Declines.Select(finding => finding.Message)).IsEmpty();
        await Assert.That(Of(built, GroundCriteria.GroundMarkedOverVoid).Select(finding => finding.Message)).IsEmpty();
        await Assert.That(Of(built, EnclosureCriteria.EnclosureInBedrock).Select(finding => finding.Message)).IsEmpty();
        await Assert.That(ShownInside(built)).IsEmpty();
        await Assert.That(VoidClosed(built)).IsEmpty();
    }

    // A lane floored at 8 with a flight rising 4 under land 24 in grass over dirt with sandstone walls, lined in
    // stone bricks, with a room under a lower roof touching it at x 4|5.
    private static readonly string Climbing = Board
        .Replace("\"layers\"", """
        "themes": {"turf":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":3}},
           {"id":"wall","material":{"kind":"solid","id":24},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":2},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]},
         "lining":{"paint":[
           {"id":"fill","material":{"kind":"solid","id":98}},
           {"id":"wall","material":{"kind":"solid","id":98},"masks":[{"kind":"blocks","blocks":["air"],"side":"beside"}]},
           {"id":"surface","material":{"kind":"solid","id":98},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5,"not":true}]},
           {"id":"rim","material":{"kind":"solid","id":1},"masks":[{"kind":"depth","to":1},{"kind":"blocks","blocks":["air"],"side":"beside","within":1.5}]}]}},
        "layers"
        """)
        .Replace("\"height\": 12,", "\"height\": 24, \"theme\": \"turf\",")
        .Replace("\"operation\": \"enclose\",", "\"operation\": \"enclose\", \"theme\": \"lining\",")
        .Replace("\"width\": 5", "\"width\": 5, \"rise\": 4")
        .Replace("""
            "vertices": [[-4, 20], [5, 20], [5, 50], [-4, 50]], "entries": [{ "edge": 0, "width": 5, "rise": 4 }] }
        """.Trim(), """
            "vertices": [[-4, 20], [5, 20], [5, 50], [-4, 50]], "entries": [{ "edge": 0, "width": 5, "rise": 4 }] },
          { "id": "room", "type": "polygon", "operation": "enclose", "floor": 0, "height": 8, "clearance": 6,
            "vertices": [[5, 40], [12, 40], [12, 48], [5, 48]] }
        """.Trim());

    private static bool IsLand((int Id, int Data) block) => block.Id is Blocks.Grass or Blocks.Dirt or Blocks.Sandstone;

    [Test]
    public async Task The_treads_the_cheek_walls_and_a_lower_roofs_face_take_the_enclosures_paint_and_the_plate_the_lands()
    {
        var built = WorldBuilder.Build(Climbing, Turned);
        var world = built.World;
        var lane = built.Enclosures!.First(enclosure => enclosure.Floor.ContainsKey((0, 30)));
        var entry = lane.Entries.Single();

        await Assert.That(lane.Shapes).Contains("room");
        foreach (var (cell, top) in entry.Place.Where(plate => built.Surface.GetValueOrDefault(plate.Key) == plate.Value))
            await Assert.That(world.GetBlock(cell.X, top - 1, cell.Z).Id).IsEqualTo(Blocks.Grass).Because($"plate ({cell.X}, {cell.Z})");
        await Assert.That(lane.RoofYAt((5, 44))).IsLessThan(lane.RoofY);
        foreach (var (cell, top) in entry.Flight.Where(tread => !entry.Passage.ContainsKey(tread.Key)))
            await Assert.That(IsLand(world.GetBlock(cell.X, top - 1, cell.Z))).IsFalse().Because($"tread ({cell.X}, {cell.Z})");
        await Assert.That(entry.Cheeks.Count).IsGreaterThan(0);
        foreach (var (cell, top) in entry.Cheeks)
            for (var y = Math.Max(1, top - 6); y < top; y++)
                await Assert.That(IsLand(world.GetBlock(cell.X, y, cell.Z))).IsFalse().Because($"cheek ({cell.X}, {y}, {cell.Z})");
        for (var y = lane.RoofYAt((5, 44)) + 1; y < lane.RoofY; y++)
        {
            await Assert.That(world.GetBlock(4, y, 44).Id).IsEqualTo(Blocks.Air);
            await Assert.That(IsLand(world.GetBlock(5, y, 44))).IsFalse().Because($"the face at (5, {y}, 44)");
        }
    }

    // A build area across a gap cut through the lane's floor, x -4..4, z 34..37, under the roof.
    private static readonly string Gapped = Board.Replace("\"width\": 5 }] }", """
        "width": 5 }] },
          { "id": "gap", "type": "polygon", "operation": "subtract", "vertices": [[-4, 34], [5, 34], [5, 38], [-4, 38]] }
        """.Trim());

    [Test]
    public async Task A_build_gap_under_the_roof_is_marked_where_it_faces_the_void_as_in_the_open()
    {
        var built = WorldBuilder.Build(Gapped, new MapIntent
        {
            Build = new BuildIntent { MaxHeight = 40, Areas = [new Rectangle(-4, 34, 5, 38)] },
        });
        var lane = built.Enclosures!.First(enclosure => enclosure.Floor.ContainsKey((0, 30)));

        await Assert.That(lane.Floor.ContainsKey((0, 35))).IsFalse();
        await Assert.That(lane.Void.Contains((0, 35))).IsTrue();
        foreach (var z in Enumerable.Range(34, 4))
        {
            await Assert.That(built.World.GetBlock(-6, OutlineRecipe.Course, z)).IsEqualTo((Blocks.RedstoneWire, 0)).Because($"west side at z {z}");
            await Assert.That(built.World.GetBlock(6, OutlineRecipe.Course, z)).IsEqualTo((Blocks.RedstoneWire, 0)).Because($"east side at z {z}");
        }
        await Assert.That(built.World.GetBlock(0, OutlineRecipe.Course, 32).Id).IsNotEqualTo(Blocks.RedstoneWire)
            .Because("the floor the gap is cut through docks its ends");
    }
}
