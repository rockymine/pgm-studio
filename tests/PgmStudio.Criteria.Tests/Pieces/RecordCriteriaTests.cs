using PgmStudio.Build.Recipes.Observers;
using PgmStudio.Build;
using PgmStudio.Build.Lay;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class RecordCriteriaTests
{
    private static readonly PieceId Monument = new(PieceKinds.WoolMonument, "spawn-1:0", 0);
    private static readonly PieceId Marker = new(PieceKinds.Marker, "woolRoom:wool-1", 0);

    // Flat ground 0..9 over a 21 by 21 board.
    private static WorldProvenance Board()
    {
        var record = new WorldProvenance();
        record.LayRect(-10, -10, 10, 10, 0, 9);
        return record;
    }

    private static void Part(WorldProvenance record, PieceId owner, string part, int floor, int top) =>
        record.Lay([(0, 0)], floor, top, owner, part);

    private static bool Met(WorldProvenance record, string criterion, PieceId? piece = null) =>
        CriteriaCatalogue.Judge(new Space(record), RecordCriteria.All).Single(judgement => judgement.Criterion.Name == criterion
            && (piece is null || judgement.Subject.Piece == piece)).Met;

    [Test]
    public async Task Every_criterion_names_a_catalogued_relation_and_a_piece_kind_once()
    {
        foreach (var criterion in RecordCriteria.All)
        {
            await Assert.That(MeasureCatalogue.Named.Any(relation => relation.Name == criterion.Relation)).IsTrue();
            if (criterion.Subject.Word is { } kind) await Assert.That(PieceKinds.All).Contains(kind);
        }
        await Assert.That(RecordCriteria.All.Select(criterion => criterion.Name).Distinct().Count()).IsEqualTo(RecordCriteria.All.Count);
    }

    [Test]
    public async Task A_pedestal_on_the_ground_stands_whatever_its_cap_does()
    {
        var record = Board();
        Part(record, Monument, StampParts.Pedestal, 10, 10);
        Part(record, Monument, StampParts.Cap, 12, 12);

        await Assert.That(Met(record, "pedestal stands")).IsTrue();
    }

    [Test]
    public async Task A_pedestal_hanging_over_the_ground_does_not_stand()
    {
        var record = Board();
        Part(record, Monument, StampParts.Pedestal, 12, 12);

        await Assert.That(Met(record, "pedestal stands")).IsFalse();
    }

    [Test]
    public async Task A_marker_dug_into_the_ground_does_not_float()
    {
        var record = Board();
        Part(record, Marker, "cube", 8, 9);

        await Assert.That(Met(record, "marker floats")).IsFalse();
    }

    [Test]
    public async Task A_marker_in_the_sky_floats()
    {
        var record = Board();
        Part(record, Marker, "cube", 30, 31);

        await Assert.That(Met(record, "marker floats")).IsTrue();
    }

    [Test]
    public async Task A_pad_meeting_its_bank_only_at_a_corner_is_judged_and_ground_is_not()
    {
        var pad = new PieceId(PieceKinds.Object, "lily-pads", 0);
        var record = new WorldProvenance();
        record.Lay(0, 0, 0, 12);
        record.Lay(1, 1, 13, 13, pad);

        await Assert.That(Met(record, "no corner touch", pad)).IsFalse();
        await Assert.That(CriteriaCatalogue.Judge(new Space(record), RecordCriteria.All).Count(judgement => judgement.Criterion.Name == "no corner touch")).IsEqualTo(1);
    }

    [Test]
    public async Task An_observer_stand_inlaid_in_a_floating_island_meets_every_observer_criterion()
    {
        var record = Board();
        record.LayRect(-6, -6, 6, 6, 28, 30, new PieceId(PieceKinds.Object, "observer-island", 0));
        Observer(record, 30);

        foreach (var name in new[] { "observer floor level", "observer holders stand", "observer floats" })
            await Assert.That(Met(record, name)).IsTrue();
    }

    [Test]
    public async Task A_bare_observer_stand_in_the_sky_is_undecorated()
    {
        var record = Board();
        Observer(record, 30);

        await Assert.That(Met(record, "observer floats")).IsTrue();
        await Assert.That(Met(record, "observer floor level")).IsFalse();
    }

    [Test]
    public async Task An_observer_stand_on_the_ground_does_not_float()
    {
        var record = Board();
        Observer(record, 10);

        await Assert.That(Met(record, "observer floats")).IsFalse();
    }

    [Test]
    [Arguments(0, false)]
    [Arguments(40, true)]
    public async Task An_observer_stand_on_ground_floats_where_no_player_reaches_that_ground(int away, bool floats)
    {
        var record = Board();
        record.LayRect(away - 5, -5, away + 5, 5, 0, 10, new PieceId(PieceKinds.Shape, "island", 0));
        record.Lay([(away, 0)], 11, 11, ObserverRecipe.Piece, StampParts.Floor);
        var places = Enumerable.Range(-5, 11).Select(x => new WalkPlace(x, 0, 11)).ToHashSet();
        var space = new Space(record, Ground: new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.FromSize(-10, -10, 60, 21)),
            Standing: Standing.Stated(new MapIntent { Spawns = [new SpawnIntent { Team = "red", X = 0.5, Z = 0.5, Height = new Height.Absolute(11) }] }));

        await Assert.That(CriteriaCatalogue.Judge(space, RecordCriteria.All).Single(judgement => judgement.Criterion.Name == "observer floats").Met).IsEqualTo(floats);
    }

    [Test]
    [Arguments("observer decorated")]
    [Arguments("observer floats")]
    public async Task A_default_platform_and_a_stand_on_played_ground_are_reports(string name) =>
        await Assert.That(RecordCriteria.All.Single(criterion => criterion.Name == name).Verdict).IsNull();

    [Test]
    public async Task A_default_platform_seats_the_stand_and_is_flagged_as_default()
    {
        var record = Board();
        var owner = ObserverRecipe.Piece;
        var pad = new List<Column> { (-1, -1), (-1, 0), (0, -1), (0, 0) };
        var platform = ObserverRecipe.Footprint([PgmStudio.Geom.Side.North]).Cells().Except(pad).ToList();
        record.Lay(pad, 30, 30, owner, StampParts.Floor);
        record.Lay(platform, 30, 30, owner, StampParts.Platform);
        var holders = new List<Column> { (-1, -3), (0, -3) };
        record.Lay(holders, 31, 31, owner, StampParts.Holders);

        foreach (var name in new[] { "observer floor level", "observer holders stand", "observer floats" })
            await Assert.That(Met(record, name)).IsTrue();
        await Assert.That(Met(record, "observer decorated")).IsFalse();
    }

    // The floor course replaces the island's top over the stand's footprint; holders stand one course up.
    private static void Observer(WorldProvenance record, int floorY)
    {
        var owner = ObserverRecipe.Piece;
        var floor = ObserverRecipe.Footprint([PgmStudio.Geom.Side.North]).Cells().ToList();
        record.Lay(floor, floorY, floorY, owner, StampParts.Floor);
        var holders = new List<Column> { (-1, -3), (0, -3) };
        record.Lay(holders, floorY + 1, floorY + 1, owner, StampParts.Holders);
    }
}
