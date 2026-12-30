using PgmStudio.World;
using PgmStudio.Measures;
using PgmStudio.Minecraft.Movement;
using PgmStudio.Build.Builder;
using PgmStudio.Build.Reading;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Vocabulary;

namespace PgmStudio.Export.Tests;

using Dict = Dictionary<string, object?>;

/// <summary>What the finished map is judged by over its walk.</summary>
public sealed class MapWalkTests
{
    /// <summary>Two plates with forty blocks of void between them, and nothing bridging.</summary>
    private const string TwoIslands =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-20,"max_x":-20,"max_z":20,"height":1},
          {"id":"b","type":"rectangle","operation":"add","min_x":20,"min_z":-20,"max_x":60,"max_z":20,"height":1}],
         "groups":[]} }]}
        """;

    private static MapIntent Intent() => new()
    {
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns = [new SpawnIntent { Team = "red", X = -40, Z = 0, Height = new Height.Absolute(2), Turn = 0 }],
        Wools = [new WoolIntent { Owner = "blue", Color = "blue", Spawn = WoolSpawnIntent.At(new Pt(40, 2, 0)) }],
    };

    private static MapWalk Walked(string layout)
    {
        var built = WorldBuilder.Build(layout, Intent());
        var doc = new Dict { ["name"] = "m", ["version"] = "1.0.0" };
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        return MapWalk.Built(built, doc);
    }

    [Test]
    public async Task A_board_cut_in_two_is_refused_once()
    {
        var refusals = MapCriteria.Of(Walked(TwoIslands)).Refusals;

        await Assert.That(refusals.Select(finding => finding.Name)).IsEquivalentTo(new[] { "everything reached" });
    }

    /// <summary>One plate eighty blocks across, open to the sky.</summary>
    private const string OnePlate =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-20,"max_x":40,"max_z":20,"height":1}],
         "groups":[]} }]}
        """;

    [Test]
    public async Task A_monument_in_the_open_is_found_and_its_box_is_what_the_eye_looks_for()
    {
        var intent = Intent() with
        {
            Wools = [],
            Destroyables = [new DestroyableIntent { Recipe = "pillar-3", Owner = "blue", Name = "Monument", Anchor = new Pt(30, 0, 0) }],
        };
        var built = WorldBuilder.Build(OnePlate, intent);
        var doc = new Dict { ["name"] = "m", ["version"] = "1.0.0" };
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        var walk = MapWalk.Built(built, doc);

        await Assert.That(Lookout.Box(walk.Space!.Record, walk.Space.Goals.Single().Goal)!.Value).IsEqualTo(built.Standing.BoxOf(built.Intent.Destroyables!.Single())!.Value);
        var found = MapCriteria.Of(walk);
        await Assert.That(found.Select(finding => finding.Rule)).DoesNotContain(ObjectiveRules.GoalBuried);
        await Assert.That(found.Select(finding => finding.Rule)).DoesNotContain(ObjectiveRules.GoalHidden);
    }

    /// <summary>The blocks kept whole round a flag stand on the ground, so no fault names their columns as void.</summary>
    [Test]
    public async Task The_guarded_post_of_a_flag_on_solid_ground_is_no_ground_a_player_misses()
    {
        var intent = Intent() with
        {
            Wools = [],
            Flags = [new FlagIntent { Name = "Flag", Posts = [new FlagPostIntent { X = 0.5, Z = 0.5, Height = new Height.Absolute(1) }] }],
            Build = new BuildIntent { Mode = BuildModes.Void },
        };
        var built = WorldBuilder.Build(OnePlate, intent);
        var doc = new Dict { ["name"] = "m", ["version"] = "1.0.0" };
        IntentGenerator.Apply(doc, built.Intent, built.Standing);

        await Assert.That(((Dict)doc["regions"]!).Keys.Any(id => id.StartsWith(GoalGuardGenerator.RegionId, StringComparison.Ordinal))).IsTrue();
        await Assert.That(built.World.GetBlock(0, 0, 0).Id).IsNotEqualTo(0);
        await Assert.That(MapCriteria.Of(MapWalk.Built(built, doc)).Select(finding => finding.Rule)).DoesNotContain(EditZoneRules.DeadGround);
    }

    /// <summary>A house at x 0 to 10 and a copied tree at x -6 whose crown of eight leaves has seven inside the house.</summary>
    private const string TreeIntoHouse =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-20,"max_x":60,"max_z":20,"height":10}],
         "groups":[]} }],
         "dressing":{"recipes":{"cut":{"kind":"blocks","parts":[{"name":"foot","blocks":[[0,0,0,17,0]]},
             {"name":"trunk","blocks":[[0,1,0,17,0],[0,2,0,17,0]]},{"name":"crown","blocks":[[0,3,0,18,0],
              [8,3,0,18,0],[9,3,0,18,0],[10,3,0,18,0],[11,3,0,18,0],[12,3,0,18,0],[13,3,0,18,0],[14,3,0,18,0]]}]}},
           "pieces":[{"kind":"house","id":"h","wings":[{"corners":[[0,-6],[10,6]]}]},
                    {"kind":"tree","id":"t","x":-6,"z":0,"seed":3,"recipe":"cut"}]}}
        """;

    [Test]
    public async Task A_crown_lost_to_a_house_is_reported_once_by_the_build_and_not_again_by_the_walk()
    {
        var intent = Intent() with { Spawns = [new SpawnIntent { Team = "red", X = -40, Z = 0, Height = new Height.Absolute(11), Turn = 0 }], Wools = [] };
        var built = WorldBuilder.Build(TreeIntoHouse, intent);
        var doc = new Dict { ["name"] = "m", ["version"] = "1.0.0" };
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        const string crown = "tree keeps its crown";

        await Assert.That(built.Dressing.Declines.Select(finding => $"{finding.Name}: {finding.Message}").Count(said => said.StartsWith(crown, StringComparison.Ordinal))).IsEqualTo(1)
            .Because(string.Join(" | ", built.Dressing.Declines.Select(finding => finding.Message)));
        await Assert.That(MapCriteria.Failing(MapWalk.Built(built, doc)).Any(finding => finding.Name == crown)).IsFalse();
        await Assert.That(PgmStudio.Criteria.Judge.Ask(MapWalk.Built(built, doc).Space!, PgmStudio.Criteria.LossCriteria.TreeKeepsItsCrown).Count(judgement => !judgement.Met)).IsEqualTo(1);
    }

    /// <summary>A house, a boulder, a tree and a path apart from each other on one plate turned half round.</summary>
    private const string Dressed =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[
          {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-40,"max_x":60,"max_z":40,"height":10}],
         "groups":[]} }],
         "dressing":{"recipes":{"rock":{"kind":"boulder","form":"round","size":5},"oak":{"kind":"tree","species":"oak","height":9}},
           "pieces":[{"kind":"house","id":"h","wings":[{"corners":[[10,-30],[20,-20]]}]},
           {"kind":"boulder","id":"b","x":0,"z":31,"recipe":"rock","seed":3},
           {"kind":"tree","id":"t","x":45,"z":20,"recipe":"oak","seed":4}]},
         "paint":[{"id":"s","label":"path","outline":{"type":"polyline","vertices":[[10,10],[30,10]],"radius":2},"material":{"kind":"solid","id":13}}]}
        """;

    [Test]
    public async Task The_ground_pieces_cover_is_the_same_on_the_drawn_board_and_on_the_built_map()
    {
        var intent = Intent() with { Spawns = [new SpawnIntent { Team = "red", X = -40, Z = 0, Height = new Height.Absolute(11), Turn = 0 }], Wools = [], Symmetry = new Fold(FoldMode.Rot180) };
        var built = WorldBuilder.Build(Dressed, intent);
        var drawn = PlacedPieces.Covered(Dressed, intent.Symmetry!, PieceKinds.PlacedOnGround);

        var laid = Subject.Columns(built.Provenance, PieceKinds.PlacedOnGround)
            .Except(Columns.Of(Subject.Columns(built.Provenance, PieceKinds.Spawn)));
        await Assert.That(laid.Contains(0, 31)).IsTrue().Because("the boulder stands");
        await Assert.That(drawn.Except(laid)).IsEmpty();
        await Assert.That(laid.Except(drawn).Select(column => column.StepsTo(column.NearestWithin(3, drawn.Contains)!.Value)).Distinct()).IsEquivalentTo([1])
            .Because("only the eaves of the house reach past its drawn plan");
    }

    /// <summary>A shed drawn as a layer in the corner of a plate turned half round, far from the way between the spawns.</summary>
    private const string Shed =
        """
        {"symmetry":{"mode":"rot_180","centerX":0,"centerZ":0},"pieces":[{"id":"shed","kind":"object"}],"layers":[
          {"id":"ground","base_y":0,"layout":{"shapes":[
            {"id":"a","type":"rectangle","operation":"add","min_x":-60,"min_z":-40,"max_x":60,"max_z":40,"height":10}],"groups":[]}},
          {"id":"shed-base","base_y":10,"piece":"shed","layout":{"shapes":[
            {"id":"base","type":"rectangle","operation":"add","min_x":40,"min_z":30,"max_x":50,"max_z":36,"height":4}],"groups":[]}}]}
        """;

    [Test]
    public async Task An_object_drawn_out_of_layers_covers_its_ground_on_the_drawn_board_as_on_the_built_map()
    {
        var intent = Intent() with { Spawns = [new SpawnIntent { Team = "red", X = -40, Z = 0, Height = new Height.Absolute(11), Turn = 0 }], Wools = [], Symmetry = new Fold(FoldMode.Rot180) };
        var laid = Columns.Of(Subject.Columns(WorldBuilder.Build(Shed, intent).Provenance, PieceKinds.Object));
        var ways = WayGround.Between(BoardReading.Space(Shed, intent)!)!;

        await Assert.That(laid.Count).IsEqualTo(2 * 10 * 6);
        await Assert.That(laid.Any(ways.Uses)).IsFalse().Because("the shed stands off every way");
        var covered = PlacedPieces.Covered(Shed, intent.Symmetry!, PieceKinds.PlacedOnGround);
        await Assert.That(covered.Except(laid)).IsEmpty();
        await Assert.That(laid.Except(covered)).IsEmpty();
        await Assert.That(ways.Off.Intersect(laid)).IsEmpty();
    }

    [Test]
    public async Task Without_a_walk_a_criterion_that_reads_one_answers_nothing_and_none_asked_of_a_placed_piece_does()
    {
        var intent = Intent() with
        {
            Spawns = [new SpawnIntent { Team = "red", X = -40, Z = 0, Height = new Height.Absolute(11), Turn = 0 }], Wools = [], Symmetry = new Fold(FoldMode.Rot180),
            Destroyables = [new DestroyableIntent { Recipe = "pillar-3", Owner = "red", Name = "Monument", Anchor = new Pt(-20, 11, 0) }],
        };
        var built = WorldBuilder.Build(Dressed, intent);
        var doc = new Dict { ["name"] = "m", ["version"] = "1.0.0" };
        IntentGenerator.Apply(doc, built.Intent, built.Standing);
        var walked = MapWalk.Built(built, doc).Space!;
        var unwalked = walked with { Ground = null };
        static List<string> Answers(IEnumerable<PgmStudio.Criteria.Judgement> judged) => [.. judged.Select(judgement => $"{judgement.Criterion.Name} {judgement.Named} {judgement.Met} {judgement.Measured}")];

        var silent = 0;
        foreach (var criterion in PgmStudio.Criteria.CriteriaCatalogue.All)
        {
            var (with, without) = (Answers(PgmStudio.Criteria.CriteriaCatalogue.Judge(walked, criterion)), Answers(PgmStudio.Criteria.CriteriaCatalogue.Judge(unwalked, criterion)));
            if (without.Count == 0 && with.Count > 0) silent++;
            else await Assert.That(without).IsEquivalentTo(with).Because(criterion.Name);
        }
        await Assert.That(silent).IsGreaterThan(0);

        foreach (var placed in walked.Record.Pieces.Where(piece => PieceKinds.AtAPoint.Contains(piece.Id.Kind)))
        {
            var asked = PgmStudio.Criteria.CriteriaCatalogue.All.Where(criterion => criterion.Subject is { Kind: SubjectKind.Piece } subject
                && (subject.Word is not null || subject.Only is not null) && subject.Names(walked.Record, placed.Id, subject.Part)).ToList();
            await Assert.That(asked).IsNotEmpty();
            foreach (var criterion in asked)
                await Assert.That(Answers(PgmStudio.Criteria.Judge.Ask(unwalked, criterion, placed.Id))).IsEquivalentTo(Answers(PgmStudio.Criteria.Judge.Ask(walked, criterion, placed.Id))).Because(criterion.Name);
        }
    }
}
