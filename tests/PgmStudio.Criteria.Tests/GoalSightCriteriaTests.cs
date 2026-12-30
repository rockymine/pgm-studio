using PgmStudio.Measures;
using PgmStudio.Geom;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Intent;
using PgmStudio.Tests;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

public sealed class GoalSightCriteriaTests
{
    private const int Side = 20;

    private static readonly PieceId Monument = new(PieceKinds.Destroyable, "monument", 0);
    private static readonly PieceId House = new(PieceKinds.House, "hut", 0);

    private static IReadOnlyList<Criterion> Judge(bool housed)
    {
        var record = new WorldProvenance();
        record.LayRect(0, 0, Side, Side, 0, 9);
        static bool Wall(Column cell) =>
            cell.X is 6 or 14 && cell.Z is >= 6 and <= 14 || cell.Z is 6 or 14 && cell.X is >= 6 and <= 14;
        static bool Inside(Column cell) => cell.X is > 6 and < 14 && cell.Z is > 6 and < 14;
        var places = new HashSet<WalkPlace>();
        var clear = new Dictionary<WalkPlace, int>();
        for (var x = 0; x <= Side; x++)
            for (var z = 0; z <= Side; z++)
            {
                if (housed && Wall((x, z))) continue;
                var place = new WalkPlace(x, z, 10);
                places.Add(place);
                if (housed && Inside((x, z))) clear[place] = 8;
            }
        if (housed)
        {
            var walls = Enumerable.Range(6, 9).SelectMany(x => Enumerable.Range(6, 9).Select(z => new Column(x, z))).Where(Wall).ToList();
            var roof = Enumerable.Range(7, 7).SelectMany(x => Enumerable.Range(7, 7).Select(z => new Column(x, z))).ToList();
            record.Lay(walls, 10, 18, House, StampParts.House);
            record.Lay(roof, 18, 18, House, StampParts.House);
        }
        record.Lay([(10, 10)], 14, 16, Monument, StampParts.Body);
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), PgmStudio.Geom.ColumnRect.FromSize(0, 0, Side + 1, Side + 1), Clear: clear);
        var intent = new MapIntent { Destroyables = [new DestroyableIntent { Owner = "red", Stamp = Monument }] };
        return [.. CriteriaCatalogue.Judge(new Space(record, new VoxelWorld(), ground, Standing: Standing.Stated(intent)), GoalSightCriteria.All).Where(judgement => !judgement.Met).Select(fault => fault.Criterion)];
    }

    [Test]
    public async Task A_monument_inside_a_house_is_under_a_piece_and_far_from_open_sky()
    {
        var faults = Judge(housed: true);

        await Assert.That(faults).Contains(GoalSightCriteria.GoalUnderNoRoof);
        await Assert.That(faults).Contains(GoalSightCriteria.GoalNearOpenSky);
    }

    [Test]
    public async Task A_monument_in_the_open_is_neither()
    {
        var faults = Judge(housed: false);

        await Assert.That(faults).DoesNotContain(GoalSightCriteria.GoalUnderNoRoof);
        await Assert.That(faults).DoesNotContain(GoalSightCriteria.GoalNearOpenSky);
    }

    private const int Length = 60;

    private static readonly PieceId Red = new(PieceKinds.Spawn, "red", 0);
    private static readonly Subject RedHouse = new Subject(Red.For(PieceKinds.House)) with { Word = PieceKinds.Spawn };
    private static readonly PieceId Room = new(PieceKinds.WoolRoom, "wool", 0);

    private static Space Strip(PieceId goal, int half = 0, int rise = 0, bool walled = false, int roofedFrom = int.MaxValue, bool enclosed = false, int secondFrom = 5, Func<int, int, bool>? level = null)
    {
        var (record, world, places) = (new WorldProvenance(), new VoxelWorld(), new HashSet<WalkPlace>());
        for (var x = 0; x <= Length + half; x++)
            for (var z = -half; z <= half; z++)
            {
                var top = 10 + ((level?.Invoke(x - Length, z) ?? Math.Max(Math.Abs(x - Length), Math.Abs(z)) <= Platform) ? rise : 0);
                record.LayRect(x, z, x, z, 0, top - 1);
                places.Add(new WalkPlace(x, z, top));
            }
        var floor = 10 + rise;
        record.Lay([(Length, 0)], floor + (goal == Room ? 1 : 2), floor + 3, goal, goal == Room ? null : StampParts.Body);
        if (goal == Room) record.LayPad(goal, Length, 0, Length, 0, floor);
        if (walled)
            for (var z = -half; z <= half; z++)
                for (var y = 10; y < 40; y++) world.SetBlock(Length - 3, y, z, PgmStudio.Minecraft.Palette.Blocks.Stone);
        var roof = places.Where(place => place.X >= roofedFrom).ToDictionary(place => place, _ => 8);
        if (roof.Count > 0)
        {
            var hall = enclosed ? new PieceId(PieceKinds.Enclosure, "hall", 0) : House;
            record.Lay([(roofedFrom, 0)], 10, 17, hall, StampParts.House);
            record.Lay([.. roof.Keys.Select(place => place.Cell).Distinct()], 18, 18, hall, StampParts.House);
        }
        var intent = new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red", X = 0.5, Z = 0.5, Height = new Height.Absolute(10), Stamp = Red }, new SpawnIntent { Team = "red", X = secondFrom + 0.5, Z = 0.5, Height = new Height.Absolute(10), Stamp = Red.At(1) }],
            Destroyables = goal == Monument ? [new DestroyableIntent { Owner = "blue", Stamp = goal }] : null,
            Wools = goal == Room ? [new WoolIntent { Owner = "blue", Spawn = WoolSpawnIntent.At(new Pt(Length + 0.5, 10, 0.5)), Stamp = goal }] : null,
        };
        var ground = new WalkGround(places, new HashSet<WalkPlace>(), ColumnRect.Around(places.Select(place => place.Cell).ToHashSet()), Clear: roof);
        return new Space(record, world, ground, Standing: Standing.Stated(intent));
    }

    private const int Platform = 2;

    private static List<Judgement> Asked(Space space, bool room = false) =>
        [.. (room ? GoalSightCriteria.OfRooms : GoalSightCriteria.All).SelectMany(criterion => Criteria.Judge.Ask(space, criterion))];

    private static IEnumerable<string> Failed(IEnumerable<Judgement> judged) =>
        judged.Where(judgement => !judgement.Met).Select(judgement => judgement.Criterion.Name);

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_goal_or_wool_room_walled_off_from_its_ground_is_hidden_and_found_late(bool room)
    {
        var judged = Asked(Strip(room ? Room : Monument, walled: true), room);
        await Assert.That(Failed(judged)).Contains(GoalSightCriteria.GoalSeenAround.Name);
        await Assert.That(Failed(judged)).Contains(GoalSightCriteria.GoalFoundEarly.Name);
        await Assert.That(judged.Where(judgement => judgement.Criterion.Name == GoalSightCriteria.GoalFoundEarly.Name).Select(judgement => judgement.Against))
            .IsEquivalentTo(new Subject?[] { RedHouse, RedHouse with { Piece = Red.At(1).For(PieceKinds.House) } });
    }

    [Test]
    public async Task A_goal_found_late_by_one_walk_alone_fails_for_that_walk_and_is_not_met_beside_it()
    {
        var judged = Asked(Strip(Monument, walled: true, secondFrom: Length - 2)).Where(judgement => judgement.Criterion == GoalSightCriteria.GoalFoundEarly).ToList();
        await Assert.That(judged.Select(judgement => (judgement.Met, judgement.Against))).IsEquivalentTo(new (bool, Subject?)[] { (false, RedHouse) });
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task A_goal_or_wool_room_in_the_open_meets_every_criterion_once_and_one_not_raised_is_not_asked_of_its_platform(bool room)
    {
        var judged = Asked(Strip(room ? Room : Monument), room);
        await Assert.That(Failed(judged)).IsEmpty();
        await Assert.That(judged.Select(judgement => judgement.Criterion))
            .IsEquivalentTo((room ? GoalSightCriteria.OfRooms : GoalSightCriteria.All).Where(criterion => criterion.Name != GoalSightCriteria.GoalStandsLow.Name));
    }

    [Test]
    public async Task A_roof_30_blocks_deep_buries_a_wool_room_and_names_what_laid_it_but_an_enclosure_does_not()
    {
        var buried = Asked(Strip(Room, roofedFrom: Length - 30), room: true).Single(judgement => !judgement.Met);
        await Assert.That(buried.Criterion.Name).IsEqualTo(GoalSightCriteria.GoalNearOpenSky.Name);
        await Assert.That(buried.Measured!.Value).IsGreaterThan(GoalSightCriteria.SkyWalkMost);
        await Assert.That(buried.Causes!.Select(cause => cause.Did)).IsEquivalentTo(new[] { CauseDeeds.InTheWay });

        var enclosed = Asked(Strip(Room, roofedFrom: Length - 30, enclosed: true), room: true);
        await Assert.That(Failed(enclosed)).IsEmpty();
    }

    [Test]
    [Arguments(12, false)]
    [Arguments(6, null)]
    public async Task A_goal_raised_high_needs_level_ground_beside_it(int rise, bool? met)
    {
        var judged = Asked(Strip(Monument, half: 6, rise)).SingleOrDefault(judgement => judgement.Criterion == GoalSightCriteria.GoalStandsLow);
        await Assert.That(judged?.Met).IsEqualTo(met);
        if (met is false) await Assert.That(judged!.Measured!.Value).IsLessThan(GoalSightCriteria.PlatformLeast);
    }

    [Test]
    public async Task A_goal_raised_high_with_level_ground_beside_it_meets_the_rule_with_its_number()
    {
        var platform = Strip(Monument, half: 6, rise: 12, level: (x, z) => (Math.Abs(x) <= 2 && z is >= -4 and <= 3) || (x == 3 && z == 0));
        var judged = Asked(platform).Single(judgement => judgement.Criterion == GoalSightCriteria.GoalStandsLow);
        await Assert.That(judged.Met).IsTrue();
        await Assert.That(judged.Measured).IsEqualTo(GoalSightCriteria.PlatformLeast);
    }
}
