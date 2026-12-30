using System.Text.Json;
using PgmStudio.Build.Builder;
using PgmStudio.Criteria;
using PgmStudio.Geom;
using PgmStudio.Intent;
using PgmStudio.Measures;
using PgmStudio.Vocabulary;
using PgmStudio.World;

namespace PgmStudio.Export.Tests;

/// <summary>A goal's sky marker and the observer stand at the height they state, <c>over</c> the ground or <c>at</c> a course.</summary>
public sealed class StatedHeightWorldTests
{
    private const string Layout =
        """
        {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":5}],"groups":[]} }]}
        """;

    private static MapIntent Intent(ObserverIntent observer, Height? marker = null) => new()
    {
        Symmetry = new Fold(FoldMode.Rot180),
        Teams = [new TeamDef { Id = "red", Color = "red" }, new TeamDef { Id = "blue", Color = "blue" }],
        Spawns =
        [
            new SpawnIntent { Team = "red", X = -20, Z = 0, Height = new Height.Absolute(5), Turn = 0 },
            new SpawnIntent { Team = "blue", X = 20, Z = 0, Height = new Height.Absolute(5), Turn = 180 },
        ],
        Destroyables = [new DestroyableIntent { Recipe = "pillar-3", Id = "goal", Owner = "red", Anchor = new Pt(-10, 5, 20), MarkerHeight = marker }],
        Wools = [],
        Observer = observer,
        Meta = new MetaIntent { Name = "Test", Authors = [new AuthorIntent { Name = "alice" }] },
    };

    private static ObserverIntent Watching(Height? height = null, double z = 0, int y = 20) =>
        new() { X = 0, Z = z, Height = height ?? new Height.Absolute(y) };

    private static List<string> ObserverComplaints(BuiltWorld built) =>
    [
        .. CriteriaCatalogue.Judge(new Space(built.Provenance, built.World, Standing: built.Standing, Surface: built.Ground))
            .Where(judgement => !judgement.Met && judgement.Criterion.Name.Contains("observer")
                                && judgement.Criterion.Name is not ("observer decorated" or "observer floats"))
            .Select(judgement => judgement.Criterion.Name),
    ];

    private static int PadCourse(BuiltWorld built) => (int)built.Standing.Observer!.Point.Y - 1;

    [Test]
    public async Task The_pad_lies_as_many_blocks_over_the_ground_as_stated()
    {
        var onGround = WorldBuilder.Build(Layout, Intent(Watching(new Height.Area(0))));
        var raised = WorldBuilder.Build(Layout, Intent(Watching(new Height.Area(3))));

        await Assert.That(PadCourse(raised) - PadCourse(onGround)).IsEqualTo(3);
        await Assert.That(PadCourse(onGround)).IsEqualTo(5);
    }

    [Test]
    public async Task A_stated_course_is_kept_and_a_pad_inside_the_ground_is_reported()
    {
        var built = WorldBuilder.Build(Layout, Intent(Watching(new Height.Absolute(2))));

        await Assert.That(PadCourse(built)).IsEqualTo(2);
        await Assert.That(ObserverComplaints(built)).Contains("observer point clear");
    }

    [Test]
    public async Task A_stand_over_the_void_brings_no_complaint_at_a_course_or_with_no_height()
    {
        foreach (var height in new Height?[] { null, new Height.Absolute(30) })
        {
            var built = WorldBuilder.Build(Layout, Intent(Watching(height, z: 80)));

            await Assert.That(ObserverComplaints(built)).IsEmpty();
        }
    }

    private static List<(string? Rule, string? Field)> Heights(MapIntent intent, Standing standing) =>
        [.. MapFileCheck.Heights(new ComposedMap([], standing, Authored: true)).Select(finding => (finding.Rule, finding.Field))];

    [Test]
    public async Task A_stand_stating_no_height_lies_on_the_hill_under_it()
    {
        const string hilled =
            """
            {"layers": [{ "id": "ground", "base_y": 0, "layout":{"shapes":[{"id":"a","type":"rectangle","operation":"add","min_x":-40,"min_z":-40,"max_x":40,"max_z":40,"height":5},
                {"id":"hill","type":"rectangle","operation":"add","min_x":-6,"min_z":-6,"max_x":6,"max_z":6,"height":12}],"groups":[]} }]}
            """;
        var intent = Intent(new ObserverIntent { X = 0, Z = 0 });
        intent = intent with { Spawns = [.. intent.Spawns.Select(spawn => spawn with { Height = null })] };

        var built = WorldBuilder.Build(hilled, intent);

        await Assert.That(PadCourse(built)).IsEqualTo(12);
        await Assert.That(Heights(intent, built.Standing)).IsEmpty();
    }

    [Test]
    public async Task A_stand_with_no_height_and_no_ground_is_told_a_height_is_missing()
    {
        var unstated = Intent(new ObserverIntent { X = 0, Z = 80 });
        var stated = Intent(Watching(z: 80));

        await Assert.That(Heights(unstated, WorldBuilder.Build(Layout, unstated).Standing)).Contains(((string?)ExportRules.HeightMissing, (string?)"observer.height"));
        await Assert.That(Heights(stated, WorldBuilder.Build(Layout, stated).Standing).Select(one => one.Field)).DoesNotContain("observer.height");
    }

    [Test]
    public async Task A_map_without_ground_misses_every_height_not_stated()
    {
        var intent = Intent(new ObserverIntent()) with
        {
            Spawns = [new SpawnIntent { Team = "red" }, new SpawnIntent { Team = "blue", Height = new Height.Absolute(9) }],
            Starts = [new StartIntent()],
            Flags = [new FlagIntent { Posts = [new FlagPostIntent()] }],
        };

        await Assert.That(Heights(intent, Standing.Stated(intent))).IsEquivalentTo(new (string?, string?)[]
        {
            (ExportRules.HeightMissing, "observer.height"), (ExportRules.HeightMissing, "spawns[0].height"),
            (ExportRules.HeightMissing, "starts[0].height"), (ExportRules.HeightMissing, "flags[0].posts[0].height"),
        });
    }

    [Test]
    public async Task A_spawn_on_a_laid_pad_is_told_its_height_is_unused()
    {
        var intent = Intent(Watching());
        intent = intent with { Spawns = [.. intent.Spawns.Select(spawn => spawn with { Protection = [new Rectangle(spawn.X - 4, -4, spawn.X + 4, 4)] })] };

        await Assert.That(Heights(intent, WorldBuilder.Build(Layout, intent).Standing))
            .IsEquivalentTo(new (string?, string?)[] { (ExportRules.HeightUnused, "spawns[0].height"), (ExportRules.HeightUnused, "spawns[1].height") });
    }

    [Test]
    public async Task A_height_over_ground_that_is_not_there_is_reported()
    {
        var built = WorldBuilder.Build(Layout, Intent(Watching(new Height.Area(3), z: 80)));

        await Assert.That(ObserverComplaints(built)).Contains("observer at height");
    }

    [Test]
    public async Task A_marker_hangs_over_the_build_ceiling_unless_its_goal_states_a_height()
    {
        static int Marker(BuiltWorld built) => built.Provenance.LaidBox(
            built.Provenance.Pieces.First(piece => piece.Id.Kind == PieceKinds.Marker).Id, StampParts.Marker)!.Value.MinY;

        var unstated = WorldBuilder.Build(Layout, Intent(Watching()));
        var over = WorldBuilder.Build(Layout, Intent(Watching(), new Height.Area(12)));
        var at = WorldBuilder.Build(Layout, Intent(Watching(), new Height.Absolute(40)));

        await Assert.That(Marker(unstated)).IsEqualTo(unstated.Standing.MaxHeight!.Value + BuildCeiling.MarkerOver);
        await Assert.That((Marker(over), Marker(at))).IsEqualTo((17, 40));
    }

    [Test]
    public async Task A_marker_counts_from_the_ground_of_its_goals_layer_on_both_sides()
    {
        const string decked =
            """
            {"layers": [{"id": "ground", "base_y": 0, "layout": {"shapes": [{"id": "a", "type": "rectangle", "operation": "add", "min_x": -40, "min_z": -40, "max_x": 40, "max_z": 40, "height": 5}], "groups": []}},
                        {"id": "deck", "base_y": 20, "layout": {"shapes": [{"id": "d", "type": "rectangle", "operation": "add", "min_x": -30, "min_z": -30, "max_x": 30, "max_z": 30, "height": 2}], "groups": []}}]}
            """;
        var intent = Intent(Watching(y: 40), new Height.Area(12));
        intent = intent with { Destroyables = [intent.Destroyables![0] with { Layer = "ground" }] };

        var built = WorldBuilder.Build(decked, intent);
        var markers = built.Provenance.Pieces.Where(piece => piece.Id.Kind == PieceKinds.Marker)
            .Select(piece => built.Provenance.LaidBox(piece.Id, StampParts.Marker)!.Value.MinY).ToList();

        await Assert.That(markers).IsEquivalentTo(new[] { 17, 17 });
    }

    [Test]
    public async Task A_stated_height_is_read_and_written_as_a_goals_is()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var observer = JsonSerializer.Deserialize<ObserverIntent>("""{"x":0,"z":0,"height":{"over":2}}""", options)!;

        await Assert.That(observer.Height).IsEqualTo(new Height.Area(2));
        await Assert.That(JsonSerializer.Serialize(new ObserverIntent(), options)).DoesNotContain("height");
        await Assert.That(JsonSerializer.Deserialize<ObserverIntent>("""{"x":0,"z":0,"height":null}""", options)!.Height).IsNull();
        await Assert.That(JsonSerializer.Deserialize<DestroyableIntent>("""{"x":0,"z":0,"markerHeight":null}""", options)!.MarkerHeight).IsNull();
        await Assert.That(() => JsonSerializer.Deserialize<DestroyableIntent>("""{"x":0,"z":0,"height":null}""", options)).Throws<JsonException>();
        await Assert.That(() => JsonSerializer.Deserialize<ObserverIntent>("""{"height":{"each":2}}""", options)).Throws<JsonException>();
    }

    [Test]
    public async Task Heights_past_the_world_do_not_stop_the_build()
    {
        foreach (var height in new Height[] { new Height.Absolute(255), new Height.Absolute(300), new Height.Area(1000), new Height.Area(-30) })
            await Assert.That(() => WorldBuilder.Build(Layout, Intent(Watching(height), height))).ThrowsNothing();
    }
}
