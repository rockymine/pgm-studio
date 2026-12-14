using PgmStudio.Pgm.Authoring;
using PgmStudio.Pgm.Boards;
using PgmStudio.Pgm.Sketch;

namespace PgmStudio.Pgm.Tests;

/// <summary>
/// Regression anchor: compiling each seed <c>*.plan.json</c> reproduces the checked-in <c>*.layout.json</c> +
/// <c>*.intent.json</c>. Layout shapes compare as normalised rings (winding/start-independent); islands and
/// setup compare structurally; intent fields compare as sets where the original is a set. two-teams-one-wool and
/// four-teams-quarter-turn match exactly; two-teams-two-wools matches on structure, with the two documented deviations (the
/// hand-authored wool y and second-dye strings) checked leniently.
/// </summary>
public sealed class BoardSeedGoldenTests
{
    private static (SketchLayout Layout, MapIntent Intent) Compile(string name) =>
        BoardCompiler.Compile(BoardModel.Parse(BoardTestSupport.ReadFixture($"{name}.plan.json"))!);

    // The three hand-authored sketches; every other plan's sketch is the compiler's own output.
    private static readonly HashSet<string> HandAuthored = ["two-teams-one-wool", "two-teams-two-wools", "four-teams-quarter-turn"];

    private static readonly System.Text.Json.JsonSerializerOptions Written = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Every other plan compiles to the sketch checked in beside it, byte for byte, so a term test that reads
    /// the sketch reads what the composer would hand it. With <c>UPDATE_SKETCH_FIXTURES=1</c> the test writes them.</summary>
    [Test]
    public async Task Every_other_plan_compiles_to_the_sketch_beside_it()
    {
        var update = Environment.GetEnvironmentVariable("UPDATE_SKETCH_FIXTURES") == "1";
        var stale = new List<string>();
        foreach (var path in Directory.GetFiles(BoardTestSupport.FixtureDir(), "*.plan.json").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(path).Replace(".plan.json", "");
            if (HandAuthored.Contains(name)) continue;
            var (layout, intent) = Compile(name);
            var layoutText = System.Text.Json.Nodes.JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(layout, SketchLayout.Json))!
                .ToJsonString(Written) + "\n";
            var intentText = System.Text.Json.JsonSerializer.Serialize(intent, Written) + "\n";
            foreach (var (file, text) in new[] { ($"{name}.layout.json", layoutText), ($"{name}.intent.json", intentText) })
            {
                var target = Path.Combine(BoardTestSupport.FixtureDir(), file);
                if (File.Exists(target) && File.ReadAllText(target) == text) continue;
                if (update) File.WriteAllText(target, text);
                else stale.Add(file);
            }
        }
        await Assert.That(stale).IsEmpty().Because("run the Pgm tests with UPDATE_SKETCH_FIXTURES=1 after a deliberate compiler change");
    }

    // ── layout (all three: shapes + islands + setup are exact modulo ring winding/start) ────────────────

    [Test]
    [Arguments("two-teams-one-wool")]
    [Arguments("two-teams-two-wools")]
    [Arguments("four-teams-quarter-turn")]
    public async Task Compiled_layout_reproduces_the_seed(string name)
    {
        var (layout, _) = Compile(name);
        var seed = BoardTestSupport.LoadLayout($"{name}.layout.json");

        // shapes: same set of normalised rings, each with the same base height
        var got = BoardTestSupport.RingHeights(layout);
        var want = BoardTestSupport.RingHeights(seed);
        await Assert.That(got.Keys.ToHashSet().SetEquals(want.Keys)).IsTrue();
        foreach (var (ring, h) in want) await Assert.That(got[ring]).IsEqualTo(h);

        // one mirror island covering every shape
        await Assert.That(SketchLayout.Stack(layout)[0].Groups.Count).IsEqualTo(1);
        var island = SketchLayout.Stack(layout)[0].Groups[0];
        await Assert.That(island.Mirrors).IsEqualTo(SketchLayout.Stack(seed)[0].Groups[0].Mirrors);
        var refRings = island.ShapeIds
            .Select(id => BoardTestSupport.NormRing(SketchLayout.Stack(layout)[0].Shapes.Single(s => s.Id == id).Vertices ?? []))
            .ToHashSet();
        await Assert.That(refRings.SetEquals(got.Keys)).IsTrue();

        // setup
        await Assert.That(layout.Setup!.MirrorMode).IsEqualTo(seed.Setup!.MirrorMode);
        await Assert.That(layout.Setup!.Center!.Cx).IsEqualTo(seed.Setup!.Center!.Cx);
        await Assert.That(layout.Setup!.Center!.Cz).IsEqualTo(seed.Setup!.Center!.Cz);
        await Assert.That(layout.Setup!.Bbox!.MinX).IsEqualTo(seed.Setup!.Bbox!.MinX);
        await Assert.That(layout.Setup!.Bbox!.MaxX).IsEqualTo(seed.Setup!.Bbox!.MaxX);
        await Assert.That(layout.Setup!.Bbox!.MinZ).IsEqualTo(seed.Setup!.Bbox!.MinZ);
        await Assert.That(layout.Setup!.Bbox!.MaxZ).IsEqualTo(seed.Setup!.Bbox!.MaxZ);
    }

    // ── intent: teams/spawns/build/observer exact on the two exact seeds ─────────────────────────────────

    [Test]
    [Arguments("two-teams-one-wool")]
    [Arguments("four-teams-quarter-turn")]
    public async Task Compiled_intent_matches_the_seed_exactly(string name)
    {
        var (_, intent) = Compile(name);
        var seed = BoardTestSupport.LoadIntent($"{name}.intent.json");
        await AssertTeamsSpawnsBuildObserver(intent, seed);

        // wools: same set of (owner, colour, spawn point)
        var got = intent.Wools!.Select(w => (w.Owner, w.Color, BoardTestSupport.T(w.Spawn))).ToHashSet();
        var want = seed.Wools!.Select(w => (w.Owner, w.Color, BoardTestSupport.T(w.Spawn))).ToHashSet();
        await Assert.That(got.SetEquals(want)).IsTrue();
    }

    [Test]
    public async Task Compiled_2wool_intent_matches_structurally()
    {
        var (_, intent) = Compile("two-teams-two-wools");
        var seed = BoardTestSupport.LoadIntent("two-teams-two-wools.intent.json");
        await AssertTeamsSpawnsBuildObserver(intent, seed);

        // wools: owner + XZ position match as a set (the y and non-team dye strings are documented deviations)
        var got = intent.Wools!.Select(w => (w.Owner, w.Spawn.X, w.Spawn.Z)).ToHashSet();
        var want = seed.Wools!.Select(w => (w.Owner, w.Spawn.X, w.Spawn.Z)).ToHashSet();
        await Assert.That(got.SetEquals(want)).IsTrue();

        // colours are distinct (unique wool ids) and each team's first wool takes the team colour
        await Assert.That(intent.Wools!.Select(w => w.Color).Distinct().Count()).IsEqualTo(intent.Wools!.Count);
        await Assert.That(intent.Wools!.Any(w => w.Owner == "red" && w.Color == "red")).IsTrue();
        await Assert.That(intent.Wools!.Any(w => w.Owner == "blue" && w.Color == "blue")).IsTrue();
        // the concrete dye choices reproduce the seed's hand-authored orange / light_blue
        await Assert.That(intent.Wools!.Any(w => w.Color == "orange")).IsTrue();
        await Assert.That(intent.Wools!.Any(w => w.Color == "light_blue")).IsTrue();
    }

    private static async Task AssertTeamsSpawnsBuildObserver(MapIntent intent, MapIntent seed)
    {
        await Assert.That(intent.Teams!.Select(t => (t.Id, t.Name, t.Color)).ToList())
            .IsEquivalentTo(seed.Teams!.Select(t => (t.Id, t.Name, t.Color)).ToList());
        await Assert.That(intent.MaxPlayers).IsEqualTo(seed.MaxPlayers);

        var gotSpawns = intent.Spawns.Select(s => (s.Team, BoardTestSupport.T(s.Point), s.Yaw)).ToHashSet();
        var wantSpawns = seed.Spawns.Select(s => (s.Team, BoardTestSupport.T(s.Point), s.Yaw)).ToHashSet();
        await Assert.That(gotSpawns.SetEquals(wantSpawns)).IsTrue();

        await Assert.That(intent.Build!.MaxHeight).IsEqualTo(seed.Build!.MaxHeight);
        var gotAreas = intent.Build!.Areas.Select(area => BoardTestSupport.R(area.Rect)).ToHashSet();
        var wantAreas = seed.Build!.Areas.Select(area => BoardTestSupport.R(area.Rect)).ToHashSet();
        await Assert.That(gotAreas.SetEquals(wantAreas)).IsTrue();

        await Assert.That(BoardTestSupport.T(intent.Observer!.Point)).IsEqualTo(BoardTestSupport.T(seed.Observer!.Point));
        await Assert.That(intent.Observer!.Yaw).IsEqualTo(seed.Observer!.Yaw);
    }
}
