using PgmStudio.Build.Stamping;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class AlignmentCriteriaTests
{
    private static readonly StampId Monument = new(ThingKinds.Destroyable, "monument", 0);

    private static IReadOnlyList<PieceJudgement> Judge(int floorLast, int monumentX)
    {
        var record = new WorldProvenance();
        record.ClaimRect(0, 0, floorLast, floorLast, 0, 9);
        record.ClaimRect(-10, -10, 20, -1, 0, 4);
        record.Claim([(monumentX, monumentX)], RecordFixtures.Courses([(monumentX, monumentX)], 14, 16), Monument, ObjectiveStamper.BodyPart);
        var intent = new MapIntent { Destroyables = [new DestroyableIntent { Owner = "red", Stamp = Monument }] };
        return AlignmentCriteria.Judge(record, intent, new WalkGround(new HashSet<WalkPlace>(), new HashSet<WalkPlace>(), new CellRect(0, 0, 1, 1)));
    }

    [Test]
    public async Task A_one_block_monument_on_an_even_floor_cannot_centre()
    {
        var faults = Judge(floorLast: 3, monumentX: 1);

        await Assert.That(faults.Select(fault => fault.Criterion)).IsEquivalentTo([AlignmentCriteria.GoalCentres]);
    }

    [Test]
    public async Task A_one_block_monument_on_an_odd_floor_is_judged_on_its_offset()
    {
        await Assert.That(Judge(floorLast: 4, monumentX: 2)).IsEmpty();
        await Assert.That(Judge(floorLast: 4, monumentX: 1).Select(fault => fault.Criterion))
            .IsEquivalentTo([AlignmentCriteria.GoalCentred]);
    }

    private static readonly StampId Room = new(ThingKinds.WoolRoom, "room", 0);

    private static IReadOnlyList<PieceJudgement> Pad(int padWidth)
    {
        var record = new WorldProvenance();
        var cells = Enumerable.Range(0, 7).SelectMany(x => Enumerable.Range(0, 7).Select(z => (x, z))).ToList();
        var door = Enumerable.Range(2, 3).Select(x => (x, 6)).ToHashSet();
        var walls = cells.Where(cell => cell.x is 0 or 6 || cell.z is 0 or 6).Where(cell => !door.Contains(cell)).ToList();
        var pad = Enumerable.Range(2, padWidth).SelectMany(x => Enumerable.Range(2, 2).Select(z => (x, z))).ToList();
        record.Claim(cells, RecordFixtures.Courses(cells, 9, 9), Room);
        record.Claim(walls, RecordFixtures.Courses(walls, 10, 13), Room);
        record.Claim(cells, RecordFixtures.Courses(cells, 14, 14), Room);
        record.Claim(pad, RecordFixtures.Courses(pad, 9, 9), Room, PadStamp.PadPart);
        var places = cells.Where(cell => !walls.Contains(cell)).Select(cell => new WalkPlace(cell.x, cell.z, 10)).ToHashSet();
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), new CellRect(0, 0, 7, 8));
        return [.. AlignmentCriteria.Judge(record, new MapIntent(), ground).Where(fault => fault.Criterion == AlignmentCriteria.PadCentresOnDoor)];
    }

    [Test]
    public async Task An_even_pad_cannot_centre_on_an_odd_door()
    {
        await Assert.That(Pad(padWidth: 2)).Count().IsEqualTo(1);
        await Assert.That(Pad(padWidth: 3)).IsEmpty();
    }
}
