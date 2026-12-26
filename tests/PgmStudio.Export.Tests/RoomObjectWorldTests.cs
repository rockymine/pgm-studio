using System.Text.Json;
using PgmStudio.Build.Reading;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>An object may stand for the house of a spawn or a wool room.</summary>
public sealed class RoomObjectWorldTests
{
    private const int Ground = 8;

    private const string Spawn = "spawn-red";
    private const string Wool = "wool-red-red";

    private static readonly JsonElement NoBuilding = JsonDocument.Parse("null").RootElement;

    private static readonly RoomHouse Open = RoomHouse.Over(new Rectangle(11, -31, 20, -22)) with { Style = NoBuilding };

    private static TestBoard Board(RoomHouse? spawnHouse) => new TestBoard(name: "Room Object")
        .Land(-40, -45, 40, -5, Ground)
        .Build(new Rectangle(-40, -5, 40, 5))
        .Spawn(new Rectangle(8, -34, 23, -17), new Pt(15.5, Ground, -26.5), 0, Side.South)
        .Wool(new Rectangle(-24, -34, -7, -17), new Pt(-15.5, Ground, -26.5), Side.South)
        .With(intent => intent with
        {
            Spawns = [intent.Spawns[0] with { House = spawnHouse }],
            Wools = [intent.Wools![0] with { House = RoomHouse.Over(new Rectangle(-20, -31, -11, -22)) with { Style = NoBuilding, Chests = [[2, 2]] } }],
        });

    private static RecipeStyle Hut(bool shut = false, bool more = false, int wall = Blocks.Planks, string label = PieceKinds.House)
    {
        List<int[]> walls = [], roof = [];
        foreach (var (x, z) in ColumnRect.FromSize(-4, -4, 9, 9).Cells())
        {
            roof.Add([x, 4, z, wall, 0]);
            if (Math.Abs(x) < 4 && Math.Abs(z) < 4) continue;
            for (var y = 0; y < 4; y++)
                if (shut || y > 2 || !(z == 4 && Math.Abs(x) <= 1 || more && z != 4 && (Math.Abs(x) <= 1 || Math.Abs(z) <= 1))) walls.Add([x, y, z, wall, 0]);
        }
        return new RecipeStyle { Label = label, Parts = [new StatedPart("walls", walls), new StatedPart("roof", roof)] };
    }

    private static string LayoutOf(TestBoard board, params PlacedProp[] props)
    {
        var layout = board.Layout();
        layout.Dressing = JsonDocument.Parse(DressingJson.Serialize(new DressingDoc { Props = [.. props] })).RootElement;
        return layout.ToJson();
    }

    private static MapExportResult Export(TestBoard board, params PlacedProp[] props) => Export(board, LayoutOf(board, props));

    private static MapExportResult Export(TestBoard board, string layout) =>
        MapExport.BuildAndWrite(new Dictionary<string, object?> { ["name"] = "Room Object", ["version"] = "1.0.0" }, layout, board.Intent(), overrideRefusals: true);

    private static RecipeProp Hall(RecipeStyle? style = null, string? room = Spawn, bool? mirrors = null) =>
        new() { Id = "hall", X = 15, Z = -27, Room = room, Mirrors = mirrors, Style = style ?? Hut() };

    private static IEnumerable<string> Failed(MapExportResult result, string piece) =>
        result.Remarks!.Where(remark => remark.SubjectIds.Contains(piece)).Select(remark => remark.Name!);

    [Test]
    public async Task An_object_for_a_room_stands_in_it_on_both_sides_as_part_of_the_room()
    {
        var log = Export(Board(Open), Hall()).World!.Provenance;

        foreach (var image in new[] { 0, 1 })
        {
            var (hall, room) = (new PieceId(PieceKinds.House, "hall", image), new PieceId(PieceKinds.House, "spawn:0", image));
            await Assert.That(log.Listed(hall)?.Parent).IsEqualTo(room);
            await Assert.That(log.WholePieceOf(hall)).IsEqualTo(room);
            await Assert.That(log.IsOpenRoom(room)).IsFalse();
            await Assert.That(log.WholeOf(room).Count).IsGreaterThan(9 * 9 - 1);
        }
    }

    [Test]
    [Arguments(Spawn, 15, true)]
    [Arguments(null, 15, false)]
    [Arguments(Spawn, -16, false)]
    public async Task An_object_is_kept_off_every_room_but_the_one_it_names(string? room, int x, bool stands)
    {
        var world = Export(Board(Open), Hall(room: room) with { X = x }).World!;

        await Assert.That(world.Provenance.BlocksOf(new PieceId(PieceKinds.House, "hall", 0)).Count > 0).IsEqualTo(stands);
        await Assert.That(world.Declined!.Any(finding => finding.Rule == DressingRules.KeptClear)).IsEqualTo(!stands);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task An_object_that_walls_the_door_of_its_room_shut_is_refused(bool shut)
    {
        var refusal = MapExport.BuildAndWrite(new Dictionary<string, object?> { ["name"] = "Room Object", ["version"] = "1.0.0" },
            LayoutOf(Board(Open), Hall(Hut(shut))), Board(Open).Intent()).Refusal;

        await Assert.That(refusal?.Findings.Any(finding => finding.Name == "everything reached") == true).IsEqualTo(shut);
        await Assert.That(Failed(Export(Board(Open), Hall(Hut(shut))), "house:spawn:0#0").Contains("spawn walks out")).IsEqualTo(shut);
    }

    [Test]
    [Arguments(Spawn, 15)]
    [Arguments(Wool, -16)]
    public async Task An_object_with_more_openings_than_the_stated_door_draws_no_other_complaint(string room, int x)
    {
        List<string> Named(bool more) =>
            [.. Export(Board(Open), Hall(Hut(more: more), room) with { X = x }).Remarks!.Select(remark => remark.Name!).Distinct().Order(StringComparer.Ordinal)];

        await Assert.That(Named(more: true)).IsEquivalentTo(Named(more: false));
    }

    [Test]
    public async Task An_object_of_the_grounds_blocks_does_not_stand_out()
    {
        await Assert.That(Failed(Export(Board(Open), Hall(Hut(wall: Blocks.Stone))), "house:spawn:0#0")).Contains(HouseCriteria.HouseStandsOut.Name);
        await Assert.That(Failed(Export(Board(Open), Hall()), "house:spawn:0#0")).DoesNotContain(HouseCriteria.HouseStandsOut.Name);
    }

    [Test]
    public async Task A_road_that_ends_at_the_ground_of_the_room_and_short_of_the_object_is_reported()
    {
        IEnumerable<string> Ending(double from)
        {
            var layout = JsonSerializer.Deserialize<SketchLayout>(LayoutOf(Board(Open), Hall()), SketchLayout.Json)!;
            layout.Paint = [PathFixtures.Road([15.5, from], [15.5, -5.5], radius: 1)];
            return Failed(Export(Board(Open), layout.ToJson()), "road");
        }

        await Assert.That(Ending(-16.5)).Contains(PathCriteria.RoadEndsAtPlace.Name);
        await Assert.That(Ending(-22.5)).DoesNotContain(PathCriteria.RoadEndsAtPlace.Name);
    }

    [Test]
    [Arguments("spawn-green", "no spawn or wool is called")]
    [Arguments(Spawn, "still builds its own house")]
    public async Task A_room_that_is_not_there_or_has_a_house_of_its_own_is_refused(string room, string says)
    {
        var refused = await Assert.That(() => Export(Board(null), Hall(room: room))).Throws<DressingParseException>();

        await Assert.That(refused!.Field).IsEqualTo("room");
        await Assert.That(refused.Message).Contains(says);
    }

    [Test]
    public async Task Only_a_recipe_labelled_house_stands_for_a_room()
    {
        var refused = await Assert.That(() => Export(Board(Open), Hall(Hut(label: PieceKinds.Object)))).Throws<DressingParseException>();

        await Assert.That(refused!.Message).Contains("labelled 'object'");
    }
}
