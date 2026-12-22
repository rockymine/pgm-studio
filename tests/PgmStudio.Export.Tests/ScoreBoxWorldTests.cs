using PgmStudio.Build.Builder;
using PgmStudio.Build;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Pgm;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;

using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

/// <summary>
/// A score box in the world: a floor in its team's colour, air in the box, one course of cobweb in the row before it,
/// and bedrock round both only where nothing stood. Every box and its copy, and the map names each.
/// </summary>
public sealed class ScoreBoxWorldTests
{
    private const int Ground = 12;

    private static readonly TestBoard Board = new TestBoard(name: "Box Probe").Land(-40, -40, 40, 0, Ground)
        .Spawn(new Rectangle(-34, -34, -22, -22), new Pt(-28, Ground, -28), 0, Side.South);

    private static readonly MapIntent Probe = Board.Intent();

    private static readonly string Team = Probe.Teams![0].Id;

    // On the field, clear of the spawns.
    private static readonly ScoreBoxIntent OnTheField = new() { Team = Team, Box = BlockCuboid.FromLast(10, Ground, -24, 12, Ground + 2, -23), Door = EdgeWords.South };

    private static BuiltWorld Build(ScoreBoxIntent box) =>
        WorldBuilder.Build(Board.Layout().ToJson(), Probe with { ScoreBoxes = [box] });

    [Test]
    public async Task Every_box_and_its_copy_has_a_team_floor_and_a_web_directly_before_its_zone()
    {
        var built = Build(OnTheField);
        var boxes = built.Intent.ScoreBoxes!;

        await Assert.That(boxes.Select(box => box.Door!)).IsEquivalentTo(new[] { EdgeWords.South, EdgeWords.North })
            .Because("rot_180 turns the door with the box");
        foreach (var score in boxes)
        {
            var clay = TeamColours.DamageOf(score.Team, Probe.Teams);
            var web = score.Door == EdgeWords.South ? score.Box.MaxZ : score.Box.MinZ - 1;
            for (var x = score.Box.MinX; x < score.Box.MaxX; x++)
            {
                await Assert.That(built.World.GetBlock(x, score.Box.MinY, web).Id).IsEqualTo(Blocks.Cobweb);
                await Assert.That(built.World.GetBlock(x, score.Box.MinY - 1, web)).IsEqualTo((Blocks.StainedClay, clay));
            }
            foreach (var (x, y, z) in score.Box.Blocks())
            {
                await Assert.That(built.World.GetBlock(x, y, z).Id).IsEqualTo(Blocks.Air);
                await Assert.That(built.World.GetBlock(x, score.Box.MinY - 1, z)).IsEqualTo((Blocks.StainedClay, clay));
            }
        }
    }

    [Test]
    public async Task On_open_ground_the_box_brings_its_own_wall_and_leaves_its_door_open()
    {
        var built = Build(OnTheField);
        var box = OnTheField.Box;
        for (var y = box.MinY; y <= box.LastY; y++)
        {
            await Assert.That(built.World.GetBlock(box.MinX - 1, y, box.MinZ).Id).IsEqualTo(Blocks.Bedrock);
            await Assert.That(built.World.GetBlock(box.MaxX, y, box.LastZ).Id).IsEqualTo(Blocks.Bedrock);
            await Assert.That(built.World.GetBlock(box.MinX, y, box.MinZ - 1).Id).IsEqualTo(Blocks.Bedrock);
            await Assert.That(built.World.GetBlock(box.MinX - 1, y, box.MaxZ).Id).IsEqualTo(Blocks.Bedrock).Because("the wall runs on beside the cobweb");
            await Assert.That(built.World.GetBlock(box.MinX, y, box.MaxZ + 1).Id).IsEqualTo(Blocks.Air);
        }
        await Assert.That(built.World.GetBlock(box.MinX, box.MaxY, box.MinZ).Id).IsEqualTo(Blocks.Bedrock);
    }

    // Raised ground taller than the box, which stands two blocks back from its face.
    [Test]
    public async Task In_a_wall_the_box_is_a_cutout_that_lays_no_wall_and_opens_through_to_the_face()
    {
        var board = new TestBoard(name: "Box Probe").Land(-40, -40, 40, 0, Ground).Land(6, -30, 17, -20, Ground + 8);
        var built = WorldBuilder.Build(board.Layout().ToJson(), Probe with { ScoreBoxes = [OnTheField] });
        var box = OnTheField.Box;

        await Assert.That(built.Provenance.BlocksOf(new PieceId(PieceKinds.ScoreBox, "0", 0), StampParts.Wall)).IsEmpty();
        for (var z = box.MaxZ; z < -20; z++)
            await Assert.That(built.World.GetBlock(box.MinX, box.MinY + 1, z).Id).IsEqualTo(Blocks.Air).Because($"the passage is open at z {z}");
        await Assert.That(built.World.GetBlock(box.MinX - 1, box.MinY, box.MinZ).Id).IsNotEqualTo(Blocks.Air);
    }

    [Test]
    public async Task A_box_that_states_no_door_opens_toward_the_spawn_of_its_team()
    {
        var spawn = Probe.Spawns.First(home => home.Team == Team).Point;
        var built = Build(OnTheField with { Door = null });
        var toward = Sides.Toward((OnTheField.Box.CentreX, OnTheField.Box.CentreZ), (spawn.X, spawn.Z));

        await Assert.That(built.Intent.ScoreBoxes![0].Door).IsEqualTo(toward.Word());
        await Assert.That(built.Intent.ScoreBoxes![1].Door).IsEqualTo(toward.Opposite().Word());
    }

    [Test]
    public async Task A_player_walks_into_every_box()
    {
        var built = Build(OnTheField);
        var doc = Doc(built);
        await Assert.That(PgmStudio.Analysis.Playability.Traversability.Check(doc, BuiltWalk.Ground(built, doc)).Findings).IsEmpty();
    }

    [Test]
    public async Task The_map_names_every_box_the_world_holds()
    {
        var map = MapParser.ParseXmlString(XmlWriter.ToXml(Deserializer.FromDict(Doc(Build(OnTheField)))));
        await Assert.That(map.Score!.Boxes.Count).IsEqualTo(2).Because("the map fans nothing the world did not");
    }

    [Test]
    public async Task A_box_that_brings_its_own_bedrock_gets_the_bedrock_complaints()
    {
        var failing = Failing(Build(OnTheField));
        await Assert.That(failing).Contains(nameof(BlockCriteria.BedrockWhereAllowed));
        await Assert.That(failing).Contains(nameof(BlockCriteria.BedrockHidden));
    }

    [Test]
    [Arguments(0, false)]
    [Arguments(1, true)]
    [Arguments(-1, true)]
    public async Task A_door_floor_one_block_off_the_ground_complains(int rise, bool complains)
    {
        var box = OnTheField.Box;
        var failing = Failing(Build(OnTheField with { Box = box with { MinY = box.MinY + rise, MaxY = box.MaxY + rise } }));
        await Assert.That(failing.Contains(nameof(ScoreBoxCriteria.ScoreBoxLevel))).IsEqualTo(complains);
        await Assert.That(failing).DoesNotContain(nameof(ScoreBoxCriteria.ScoreZoneBehindWeb));
    }

    [Test]
    public async Task A_web_missing_before_the_zone_or_standing_in_it_complains()
    {
        var box = OnTheField.Box;
        foreach (var (x, z, block) in new[] { (box.MinX, box.MaxZ, Blocks.Air), (box.MinX, box.LastZ, Blocks.Cobweb) })
        {
            var built = Build(OnTheField);
            built.World.SetBlock(x, box.MinY, z, block);
            await Assert.That(Failing(built)).Contains(nameof(ScoreBoxCriteria.ScoreZoneBehindWeb));
        }
    }

    private static List<string> Failing(BuiltWorld built)
    {
        var space = MapCriteria.SpaceOf(built, BuiltWalk.Ground(built, Doc(built)));
        return [.. CriteriaCatalogue.Judge(space).Where(judgement => !judgement.Met)
            .Select(judgement => char.ToUpperInvariant(judgement.Criterion.Name[0]) + judgement.Criterion.Name[1..]).Distinct()];
    }

    private static Dictionary<string, object?> Doc(BuiltWorld built)
    {
        var doc = new Dictionary<string, object?>();
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        return doc;
    }
}
