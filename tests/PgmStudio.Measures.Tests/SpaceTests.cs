using PgmStudio.Intent;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Measures.Tests;

/// <summary>A space over flat ground of 21 by 21 columns with one red spawn in its middle.</summary>
public sealed class SpaceTests
{
    private static readonly MapIntent Red = new() { Spawns = [new SpawnIntent { Team = "red", Point = new Pt(0.5, 9, 0.5) }] };

    [Test]
    public async Task A_space_given_other_ground_reads_the_places_reached_again()
    {
        var open = new Space(SpaceFixtures.Record(), Ground: SpaceFixtures.Ground(), Standing: Standing.Stated(Red));
        var whole = open.Reached.Count;
        var walled = open with { Ground = SpaceFixtures.Ground((x, _) => x != 5) };

        await Assert.That(whole).IsEqualTo(21 * 21);
        await Assert.That(walled.Walked.Any(place => place.X > 5)).IsFalse();
    }

    [Test]
    public async Task A_space_without_ground_or_intent_reaches_nothing()
    {
        await Assert.That(new Space(SpaceFixtures.Record(), Standing: Standing.Stated(Red)).Reached).IsEmpty();
        await Assert.That(new Space(SpaceFixtures.Record(), Ground: SpaceFixtures.Ground()).Reached).IsEmpty();
    }

    [Test]
    [Arguments(null, true, false)]
    [Arguments(PieceKinds.Spawn, false, true)]
    [Arguments(PieceKinds.WoolRoom, false, false)]
    public async Task A_house_is_named_by_its_kind_and_by_the_use_it_states(string? use, bool building, bool spawn)
    {
        var house = new PieceId(PieceKinds.House, "spawn:red", 0);
        var record = new WorldProvenance();
        record.List(new Piece(house, new Placement(default, new Height.Absolute(0)), Use: use));

        await Assert.That(Subject.Each(PieceKinds.House).Names(record, house)).IsTrue();
        await Assert.That(Subject.Building.Names(record, house)).IsEqualTo(building);
        await Assert.That(Subject.Each(PieceKinds.Spawn).Names(record, house)).IsEqualTo(spawn);
    }

    [Test]
    public async Task A_spawn_is_called_by_one_id_on_the_drawn_board_and_on_the_built_map()
    {
        var stated = new PieceId(PieceKinds.Spawn, "red", 0);
        var intent = new MapIntent { Spawns = [Red.Spawns[0] with { Stamp = stated }] };
        var record = new WorldProvenance();
        record.LayRect(0, 0, 4, 4, 9, 12, stated);

        var drawn = new Space(new WorldProvenance(), Standing: Standing.Stated(intent)).Stood.Single();
        var built = new Space(record, Standing: Standing.Stated(intent)).Stood.Single();

        await Assert.That(drawn.Subject).IsEqualTo(built.Subject);
        await Assert.That(built.Subject.Piece).IsEqualTo(record.Pieces.Single().Id);
        await Assert.That(built.Subject.Word).IsEqualTo(PieceKinds.Spawn);
    }

    [Test]
    public async Task A_subject_prints_its_piece_else_its_word_else_the_map()
    {
        var oak = new PieceId(PieceKinds.Tree, "oak", 1);

        await Assert.That(new Subject(oak, StampParts.Foot).ToString()).IsEqualTo(oak.ToString());
        await Assert.That(Subject.Each(PieceKinds.Tree).ToString()).IsEqualTo(PieceKinds.Tree);
        await Assert.That(Subject.Region("north point").ToString()).IsEqualTo("north point");
        await Assert.That(Subject.Map.ToString()).IsEqualTo("map");
    }
}
