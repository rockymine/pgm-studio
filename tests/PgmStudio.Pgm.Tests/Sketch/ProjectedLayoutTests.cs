using System.Text.Json.Nodes;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Pgm.Tests.Sketch;

/// <summary>
/// The rooms a layout is read with are the intent's: <see cref="ProjectedLayout.Of"/> draws a region and a
/// building for each spawn and wool, carrying what the layout's record says about the ground under it, and
/// <see cref="ProjectedLayout.Stored"/> takes them back out for a store. What must hold is that a layout read, left
/// alone and stored is the layout it was, and that what an edit states about a room's ground survives the
/// trip while its rectangle does not.
/// </summary>
public sealed class ProjectedLayoutTests
{
    private const string Stored = """
        {"layers":[{"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"land","type":"rectangle","operation":"add","min_x":0,"min_z":0,"max_x":60,"max_z":60}],
          "groups":[]}}],
         "rooms":{"spawn-red":{"height":9,"relief_scope":"hold","doors":["north"]},
                  "spawn-red-building":{"theme":"stone"}}}
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent
            {
                Id = "spawn-red", Team = "red", Protection = [new Rectangle(10, 10, 20, 20)], House = RoomHouse.Over(new Rectangle(12, 12, 18, 18)),
            },
        ],
        Wools = [new WoolIntent { Id = "wool-red-lime", Owner = "red", Color = "lime", Protection = [new Rectangle(30, 10, 40, 20)] }],
    };

    private static List<SketchShape> Rooms(string layoutJson) =>
        SketchLayout.Stack(SketchLayout.Parse(layoutJson))[0].Shapes.Where(shape => shape.Role is not null).ToList();

    [Test]
    public async Task Each_room_is_drawn_from_the_intent_with_its_record()
    {
        var rooms = Rooms(ProjectedLayout.Of(Stored, Intent()));

        await Assert.That(rooms.Select(room => room.Id))
            .IsEquivalentTo(new[] { "spawn-red", "spawn-red-building", "wool-red-lime", "wool-red-lime-building" });
        var spawn = rooms.Single(room => room.Id == "spawn-red");
        await Assert.That((spawn.MinX, spawn.MinZ, spawn.MaxX, spawn.MaxZ)).IsEqualTo((10.0, 10.0, 20.0, 20.0));
        await Assert.That(spawn.Role).IsEqualTo(StructuralRoles.Spawn);
        await Assert.That(spawn.Color).IsEqualTo("red");
        await Assert.That(spawn.ReliefScope).IsEqualTo(ReliefScopes.Hold);
        await Assert.That(spawn.Doors).IsEquivalentTo(new[] { "north" });
        await Assert.That(rooms.Single(room => room.Id == "spawn-red-building").Theme).IsEqualTo("stone");
        // A room with no record states nothing about its ground.
        await Assert.That(rooms.Single(room => room.Id == "wool-red-lime").ReliefScope).IsNull();
    }

    [Test]
    public async Task A_layout_read_and_stored_unchanged_is_the_layout_it_was()
    {
        var stored = ProjectedLayout.Stored(ProjectedLayout.Of(Stored, Intent()));

        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(stored), JsonNode.Parse(Stored))).IsTrue();
    }

    [Test]
    public async Task The_symmetry_is_drawn_in_from_the_intent_and_stays_out_of_the_store()
    {
        var symmetry = new Fold(FoldMode.Rot90, 3, -2);
        var read = ProjectedLayout.Of(Stored, Intent() with { Symmetry = symmetry });

        await Assert.That(SketchLayout.Parse(read)!.Fold()).IsEqualTo(symmetry);
        await Assert.That(JsonNode.DeepEquals(JsonNode.Parse(ProjectedLayout.Stored(read)), JsonNode.Parse(Stored))).IsTrue();
        await Assert.That(SketchLayout.Parse(ProjectedLayout.Of(read, Intent()))!.Fold()).IsEqualTo(Fold.None);
    }

    [Test]
    public async Task A_layout_holding_no_room_is_stored_byte_for_byte()
    {
        await Assert.That(ProjectedLayout.Stored(Stored)).IsEqualTo(Stored);
    }

    /// <summary>The height an author corrects on a drawn room is a statement about its ground, so it lands in
    /// the record; the rectangle the canvas held is not stored at all, since the intent says where the room
    /// is.</summary>
    [Test]
    public async Task What_an_edit_states_about_a_rooms_ground_is_kept_and_its_rectangle_is_not()
    {
        var read = JsonNode.Parse(ProjectedLayout.Of(Stored, Intent()))!;
        var spawn = ((JsonArray)read["layers"]![0]!["layout"]!["shapes"]!).OfType<JsonObject>()
            .Single(shape => shape["id"]!.GetValue<string>() == "spawn-red");
        spawn["height"] = 14;
        spawn["height_authored"] = true;
        spawn["min_x"] = 500;

        var stored = SketchLayout.Parse(ProjectedLayout.Stored(read.ToJsonString()))!;

        await Assert.That(stored.Rooms!["spawn-red"].Height).IsEqualTo(14);
        await Assert.That(stored.Rooms["spawn-red"].HeightAuthored).IsTrue();
        await Assert.That(SketchLayout.Stack(stored)[0].Shapes.Any(shape => shape.Role is not null)).IsFalse();
        await Assert.That(Rooms(ProjectedLayout.Of(stored.ToJson(), Intent())).Single(room => room.Id == "spawn-red").MinX)
            .IsEqualTo(10);
    }

    /// <summary>A region stated as a union has no one rectangle the sketch could draw.</summary>
    [Test]
    public async Task A_region_of_several_rectangles_is_not_drawn()
    {
        var intent = Intent();
        intent = intent with
        {
            Spawns = [intent.Spawns[0] with { Protection = [new Rectangle(10, 10, 20, 20), new Rectangle(20, 10, 30, 20)] }],
        };

        await Assert.That(Rooms(ProjectedLayout.Of(Stored, intent)).Select(room => room.Id))
            .IsEquivalentTo(new[] { "wool-red-lime", "wool-red-lime-building" });
    }

    /// <summary>A room stating no house is drawn with the building the world raises on it: its region inset a
    /// block on every side, as a wool room opens no side wider.</summary>
    [Test]
    public async Task A_room_stating_no_house_is_drawn_with_the_building_it_is_raised_as()
    {
        var building = Rooms(ProjectedLayout.Of(Stored, Intent())).Single(room => room.Id == "wool-red-lime-building");

        await Assert.That(building.Role).IsEqualTo(StructuralRoles.Building);
        await Assert.That((building.MinX, building.MinZ, building.MaxX, building.MaxZ)).IsEqualTo((31.0, 11.0, 39.0, 19.0));
    }

    /// <summary>A room the symmetry fills is a room the world builds, so it is drawn, named the way an
    /// unnamed piece is named.</summary>
    [Test]
    public async Task An_image_the_symmetry_fills_is_drawn_under_its_own_name()
    {
        var intent = Intent() with
        {
            Symmetry = new Fold(FoldMode.MirrorX, 50, 0),
            Wools = null,
        };

        var rooms = Rooms(ProjectedLayout.Of(Stored, intent));

        var blue = rooms.Single(room => room.Id == "spawn-blue");
        await Assert.That((blue.MinX, blue.MaxX)).IsEqualTo((80.0, 90.0));
        await Assert.That(blue.Color).IsEqualTo("blue");
    }
}
