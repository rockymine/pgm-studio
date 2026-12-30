using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>A land 61 columns long and 30 wide: red spawns at its west end, blue's wool stands at its east end, and a building or blue's spawn stands between them.</summary>
public sealed class PastCriteriaTests
{
    private const int Length = 61;

    private static readonly PieceId House = new(PieceKinds.House, "hall", 0);

    private static List<Judgement> Judge(Criterion criterion, ColumnRect stands, Func<int, int, bool> ground, Func<int, int, bool>? bridged = null, bool spawn = false)
    {
        var (places, bridges) = (new HashSet<WalkPlace>(), new HashSet<WalkPlace>());
        for (var x = 0; x < Length; x++)
            for (var z = 0; z < 30; z++)
                if (ground(x, z)) places.Add(new WalkPlace(x, z, 9));
                else if (bridged?.Invoke(x, z) == true) bridges.Add(new WalkPlace(x, z, 9));
        var piece = spawn ? new PieceId(PieceKinds.Spawn, "1", 0).For(PieceKinds.House) : House;
        var record = new WorldProvenance();
        record.List(new Piece(piece, new Placement(default, new Height.Absolute(0)), Use: spawn ? PieceKinds.Spawn : null));
        record.AddStep(new BuildStep(BuildStages.Populate, "stamp", piece)
        {
            Laid = [new StepPart(null, Columns.Of(stands).ToDictionary(cell => new Column(cell.X, cell.Z), _ => CourseSet.Span(13, 14)))],
        });
        var red = new SpawnIntent { Team = "red", Stamp = new PieceId(PieceKinds.Spawn, "0", 0), X = 2.5, Z = 3.5, Height = new Height.Absolute(9) };
        var blue = new SpawnIntent { Team = "blue", Stamp = new PieceId(PieceKinds.Spawn, "1", 0), X = stands.MinX + 0.5, Z = stands.MinZ + 0.5, Height = new Height.Absolute(9) };
        var intent = new MapIntent
        {
            Spawns = spawn ? [red, blue] : [red],
            Wools = [new WoolIntent { Owner = "blue", Color = "blue", Stamp = new PieceId(PieceKinds.WoolRoom, "0", 0), Spawn = WoolSpawnIntent.At(new Pt(58.5, 9, 3.5)) }],
        };
        return Failing.Of(new Space(record, Ground: new WalkGround(places, bridges, ColumnRect.FromSize(0, 0, Length, 30)), Standing: Standing.Stated(intent)), [criterion]).ToList();
    }

    private static bool Everywhere(int x, int z) => true;

    [Test]
    [Arguments(7, 0)]
    [Arguments(30, 1)]
    public async Task A_building_on_the_only_way_closes_it_and_one_with_ground_beside_it_does_not(int depth, int faults)
    {
        var judged = Judge(PastCriteria.WayStaysOpen, ColumnRect.FromSize(28, 0, 5, depth), Everywhere);

        await Assert.That(judged.Count).IsEqualTo(faults);
        await Assert.That(judged.All(fault => fault.Says!.Contains("no other way"))).IsTrue();
    }

    [Test]
    public async Task A_way_round_a_building_may_grow_by_ten_blocks_and_no_more()
    {
        var far = Judge(PastCriteria.WayStaysOpen, ColumnRect.FromSize(28, 0, 5, 26), Everywhere).Single();

        await Assert.That(far.Measured!.Value).IsGreaterThan(PastCriteria.LongerMost);
        await Assert.That(far.Criterion.Verdict).IsEqualTo(Severity.Decline);
        await Assert.That(Judge(PastCriteria.WayStaysOpen, ColumnRect.FromSize(28, 0, 5, 12), Everywhere)).IsEmpty();
    }

    [Test]
    public async Task A_building_across_the_land_leaves_only_a_way_that_asks_for_blocks()
    {
        bool Land(int x, int z) => z < 7;
        bool Zone(int x, int z) => z < 12;

        await Assert.That(Judge(PastCriteria.LandLeadsPast, ColumnRect.FromSize(28, 0, 5, 7), Land, Zone).Count).IsEqualTo(1);
        await Assert.That(Judge(PastCriteria.LandLeadsPast, ColumnRect.FromSize(28, 0, 5, 4), Land, Zone)).IsEmpty();
    }

    [Test]
    [Arguments(8, null)]
    [Arguments(7, 7)]
    [Arguments(3, 3)]
    public async Task The_way_past_a_building_is_as_wide_as_the_land_left_beside_it(int left, int? width)
    {
        var judged = Judge(PastCriteria.WayPastWide, ColumnRect.FromSize(28, 0, 5, 9), (_, z) => z < 9 + left);

        await Assert.That(judged.Select(fault => fault.Measured)).IsEquivalentTo(width is { } blocks ? [blocks] : Array.Empty<double?>());
    }

    [Test]
    public async Task One_wide_side_is_enough()
    {
        await Assert.That(Judge(PastCriteria.WayPastWide, ColumnRect.FromSize(28, 2, 5, 9), (_, z) => z < 19)).IsEmpty();
    }

    [Test]
    [Arguments(10, 0)]
    [Arguments(9, 1)]
    public async Task The_way_to_a_wool_past_a_spawn_is_ten_blocks_wide(int left, int faults)
    {
        await Assert.That(Judge(PastCriteria.SpawnOffWoolWay, ColumnRect.FromSize(28, 0, 9, 9), (_, z) => z < 9 + left, spawn: true).Count).IsEqualTo(faults);
    }

    [Test]
    public async Task A_narrow_way_to_a_wool_past_a_spawn_is_named_by_one_rule_only()
    {
        ColumnRect room = ColumnRect.FromSize(28, 0, 9, 9);

        await Assert.That(Judge(PastCriteria.SpawnOffWoolWay, room, (_, z) => z < 12, spawn: true).Count).IsEqualTo(1);
        await Assert.That(Judge(PastCriteria.WayPastWide, room, (_, z) => z < 12, spawn: true)).IsEmpty();
    }
}
