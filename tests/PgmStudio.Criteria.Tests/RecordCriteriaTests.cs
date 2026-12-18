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
            && (thing is null || judgement.Subject.Thing == thing)).Met;

    [Test]
    public async Task Every_criterion_names_a_catalogued_relation_and_a_thing_kind_once()
    {
        foreach (var criterion in RecordCriteria.All)
        {
            await Assert.That(MeasureCatalogue.Named.Any(relation => relation.Name == criterion.Relation)).IsTrue();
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
}
