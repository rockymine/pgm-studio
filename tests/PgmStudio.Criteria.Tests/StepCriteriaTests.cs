using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Criteria.Tests;

/// <summary>A strip 41 columns long and 5 wide: red spawns at x 0, blue's wool stands at x 40, and a shape covers the columns x 10 to 19.</summary>
public sealed class StepCriteriaTests
{
    private static readonly PieceId Shape = new(PieceKinds.Shape, "ramp", 0);

    private static List<Judgement> Judge(Criterion criterion, Func<int, int, int?> height, bool lift = false, Func<int, bool>? bridged = null, int spawnRoom = 1)
    {
        var (places, bridges) = (new HashSet<WalkPlace>(), new HashSet<WalkPlace>());
        var shape = new Dictionary<(int X, int Z), CourseSet>();
        for (var x = 0; x <= 40; x++)
            for (var z = 0; z <= 4; z++)
            {
                if (height(x, z) is not { } y) continue;
                (bridged?.Invoke(x) == true ? bridges : places).Add(new WalkPlace(x, z, y));
                if (x is >= 10 and < 20) shape[(x, z)] = CourseSet.Span(0, y - 1);
            }
        var record = new WorldProvenance();
        record.AddStep(new BuildStep(BuildStages.Ground, "lay", Shape) { Laid = [new StepPart(null, shape)] });
        record.AddStep(new BuildStep(BuildStages.GamePieces, "stamp", new PieceId(PieceKinds.Spawn, "0", 0))
        {
            Laid = [new StepPart(null, Columns.Of(ColumnRect.FromSize(0, 0, spawnRoom, 5)).ToDictionary(cell => (cell.X, cell.Z), _ => CourseSet.Span(9, 9)))],
        });
        var intent = new MapIntent
        {
            Spawns = [new SpawnIntent { Team = "red", Stamp = new PieceId(PieceKinds.Spawn, "0", 0), Point = new Pt(0.5, 10, 2.5) }],
            Wools = [new WoolIntent { Owner = "blue", Color = "blue", Stamp = new PieceId(PieceKinds.WoolRoom, "0", 0), Spawn = new Pt(40.5, height(40, 2)!.Value, 2.5) }],
        };
        var ground = new WalkGround(places, bridges, ColumnRect.FromSize(0, 0, 41, 5),
            Lifts: lift ? places.Where(place => place.X == 19).ToDictionary(place => place.Cell, _ => new[] { new WalkLift(10, 30) }) : null);
        var plate = Columns.Of(ColumnRect.FromSize(10, 0, 10, 5));
        return Failing.Of(new Space(record, Ground: ground, Standing: Standing.Stated(intent),
            Regions: new Dictionary<string, Columns> { [PlayRegions.EntryPlate] = plate }), [criterion]).ToList();
    }

    [Test]
    public async Task A_cliff_across_every_way_is_reported_with_its_height_and_is_no_verdict()
    {
        var step = Judge(StepCriteria.WayStepsWalked, (x, _) => x < 20 ? 10 : 14).Single();

        await Assert.That(step.Criterion.Verdict).IsNull();
        await Assert.That(step.Measured).IsEqualTo(4);
        await Assert.That(step.Where.Select(block => block.Y)).IsEquivalentTo([9, 13]);
    }

    [Test]
    public async Task A_cliff_with_a_stair_beside_it_is_walked_round()
    {
        await Assert.That(Judge(StepCriteria.WayStepsWalked, (x, z) => z == 0 ? Math.Clamp(x - 8, 10, 14) : x < 20 ? 10 : 14)).IsEmpty();
    }

    [Test]
    public async Task A_step_onto_a_bridge_or_off_a_ladder_is_none()
    {
        await Assert.That(Judge(StepCriteria.WayStepsWalked, (x, _) => x < 20 ? 10 : 14, bridged: x => x == 20)).IsEmpty();
        await Assert.That(Judge(StepCriteria.WayStepsWalked, (x, _) => x < 20 ? 10 : 14, lift: true)).IsEmpty();
    }

    [Test]
    [Arguments(19, 0)]
    [Arguments(20, 0)]
    [Arguments(16, 1)]
    public async Task A_ramp_arrives_where_the_ground_past_its_top_is_within_a_block(int past, int faults)
    {
        await Assert.That(Judge(StepCriteria.FlightArrives, (x, _) => x < 10 ? 10 : x < 20 ? x : past).Count).IsEqualTo(faults);
    }

    [Test]
    public async Task A_level_shape_has_no_ends()
    {
        await Assert.That(Judge(StepCriteria.FlightArrives, (x, _) => x is >= 10 and < 20 ? 15 : 10)).IsEmpty();
    }

    [Test]
    public async Task An_entry_plate_names_the_highest_step_beside_it_and_a_plate_over_the_void_its_ground()
    {
        await Assert.That(Judge(StepCriteria.EntryPlateLevel, (_, _) => 10)).IsEmpty();
        await Assert.That(Judge(StepCriteria.EntryPlateLevel, (x, _) => x < 10 ? 12 : x < 20 ? 10 : 15).Single().Measured).IsEqualTo(5);
        await Assert.That(Judge(StepCriteria.EntryPlateLevel, (x, _) => x is >= 10 and < 20 ? null : 10).Single().Says).IsEqualTo("no ground");
    }

    [Test]
    [Arguments(11, 0)]
    [Arguments(12, 2)]
    [Arguments(7, 3)]
    public async Task A_spawn_whose_every_way_out_steps_too_far_names_the_lowest_step(int door, int step)
    {
        var faults = Judge(StepCriteria.SpawnExitWalked, (x, z) => x < 10 ? 10 : z == 0 ? door : 20, spawnRoom: 10);

        await Assert.That(faults.Select(fault => fault.Measured)).IsEquivalentTo(step == 0 ? Array.Empty<double?>() : [step]);
    }
}
