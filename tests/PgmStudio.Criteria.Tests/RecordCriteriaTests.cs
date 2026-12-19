using PgmStudio.Build.Stamping;
using PgmStudio.Measures;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class RecordCriteriaTests
{
    private static readonly StampId Monument = new(ThingKinds.WoolMonument, "spawn-1:0", 0);
    private static readonly StampId Marker = new(ThingKinds.Marker, "woolRoom:wool-1", 0);

    // Flat ground 0..9 over a 21 by 21 board.
    private static WorldProvenance Board()
    {
        var record = new WorldProvenance();
        record.ClaimRect(-10, -10, 10, 10, 0, 9);
        return record;
    }

    private static void Part(WorldProvenance record, StampId owner, string part, int floor, int top) =>
        record.Claim([(0, 0)], RecordFixtures.Courses([(0, 0)], floor, top), owner, part);

    private static bool Met(WorldProvenance record, string criterion, StampId? thing = null) =>
        RecordCriteria.Judge(record).Single(judgement => judgement.Criterion.Name == criterion
            && (thing is null || judgement.Subject == thing.ToString())).Met;

    [Test]
    public async Task Every_criterion_names_a_catalogued_relation_and_a_thing_kind_once()
    {
        foreach (var criterion in RecordCriteria.All)
        {
            await Assert.That(MeasureCatalogue.Named.Any(relation => relation.Name == criterion.Reads)).IsTrue();
            if (criterion.Kind is { } kind) await Assert.That(ThingKinds.All).Contains(kind);
        }
        await Assert.That(RecordCriteria.All.Select(criterion => criterion.Name).Distinct().Count()).IsEqualTo(RecordCriteria.All.Count);
    }

    [Test]
    public async Task A_pedestal_on_the_ground_stands_whatever_its_cap_does()
    {
        var record = Board();
        Part(record, Monument, MonumentStamper.PedestalPart, 10, 10);
        Part(record, Monument, MonumentStamper.CapPart, 12, 12);

        await Assert.That(Met(record, "pedestalStands")).IsTrue();
    }

    [Test]
    public async Task A_pedestal_hanging_over_the_ground_does_not_stand()
    {
        var record = Board();
        Part(record, Monument, MonumentStamper.PedestalPart, 12, 12);

        await Assert.That(Met(record, "pedestalStands")).IsFalse();
    }

    [Test]
    public async Task A_marker_dug_into_the_ground_does_not_float()
    {
        var record = Board();
        Part(record, Marker, "cube", 8, 9);

        await Assert.That(Met(record, "markerFloats")).IsFalse();
    }

    [Test]
    public async Task A_marker_in_the_sky_floats()
    {
        var record = Board();
        Part(record, Marker, "cube", 30, 31);

        await Assert.That(Met(record, "markerFloats")).IsTrue();
    }

    [Test]
    public async Task A_pad_meeting_its_bank_only_at_a_corner_is_judged_and_ground_is_not()
    {
        var pad = new StampId(ThingKinds.Schematic, "lily-pads", 0);
        var record = new WorldProvenance();
        record.Claim(0, 0, 0, 12);
        record.Claim(1, 1, 13, 13, pad);

        await Assert.That(Met(record, "noCornerTouch", pad)).IsFalse();
        await Assert.That(RecordCriteria.Judge(record).Count(judgement => judgement.Criterion.Name == "noCornerTouch")).IsEqualTo(1);
    }

    [Test]
    public async Task An_observer_stand_inlaid_in_a_floating_island_meets_every_observer_criterion()
    {
        var record = Board();
        record.ClaimRect(-6, -6, 6, 6, 28, 30, new StampId(ThingKinds.Schematic, "observer-island", 0));
        Observer(record, 30);

        foreach (var name in new[] { "observerFloorLevel", "observerHoldersStand", "observerFloats" })
            await Assert.That(Met(record, name)).IsTrue();
    }

    [Test]
    public async Task A_bare_observer_stand_in_the_sky_is_undecorated()
    {
        var record = Board();
        Observer(record, 30);

        await Assert.That(Met(record, "observerFloats")).IsTrue();
        await Assert.That(Met(record, "observerFloorLevel")).IsFalse();
    }

    [Test]
    public async Task An_observer_stand_on_the_ground_does_not_float()
    {
        var record = Board();
        Observer(record, 10);

        await Assert.That(Met(record, "observerFloats")).IsFalse();
    }

    [Test]
    public async Task A_default_platform_seats_the_stand_and_is_flagged_as_default()
    {
        var record = Board();
        var owner = ObserverStandStamper.Owner;
        var pad = new List<(int X, int Z)> { (-1, -1), (-1, 0), (0, -1), (0, 0) };
        var platform = ObserverStandStamper.Footprint(0, 0, [PgmStudio.Geom.Side.North]).Except(pad).ToList();
        record.Claim(pad, RecordFixtures.Courses(pad, 30, 30), owner, ObserverStandStamper.FloorPart);
        record.Claim(platform, RecordFixtures.Courses(platform, 30, 30), owner, ObserverStandStamper.PlatformPart);
        var holders = new List<(int X, int Z)> { (-1, -3), (0, -3) };
        record.Claim(holders, RecordFixtures.Courses(holders, 31, 31), owner, ObserverStandStamper.HoldersPart);

        foreach (var name in new[] { "observerFloorLevel", "observerHoldersStand", "observerFloats" })
            await Assert.That(Met(record, name)).IsTrue();
        await Assert.That(Met(record, "observerDecorated")).IsFalse();
    }

    // The floor course replaces the island's top over the stand's footprint; holders stand one course up.
    private static void Observer(WorldProvenance record, int floorY)
    {
        var owner = ObserverStandStamper.Owner;
        var floor = ObserverStandStamper.Footprint(0, 0, [PgmStudio.Geom.Side.North]).ToList();
        record.Claim(floor, RecordFixtures.Courses(floor, floorY, floorY), owner, ObserverStandStamper.FloorPart);
        var holders = new List<(int X, int Z)> { (-1, -3), (0, -3) };
        record.Claim(holders, RecordFixtures.Courses(holders, floorY + 1, floorY + 1), owner, ObserverStandStamper.HoldersPart);
    }
}
