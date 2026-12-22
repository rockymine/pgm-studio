using PgmStudio.Build.Builder;
using PgmStudio.Vocabulary;
using System.Text.Json;
using PgmStudio.Pgm;
using PgmStudio.Geom;
using PgmStudio.Export;
using PgmStudio.Minecraft;
using PgmStudio.Minecraft.Anvil;
using PgmStudio.Minecraft.Palette;
using PgmStudio.Build.Stamping;
using PgmStudio.World;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Analysis.Suggest;

using PgmStudio.Tests;

namespace PgmStudio.Export.Tests;

/// <summary>
/// Core detection scored against ground truth that exists <b>by construction</b>: a board states where a core
/// is, the pipeline builds the world, and the detector has to find it there. The corpus can only ever say
/// "83% of candidates matched a declared core"; this says "the core we placed at this anchor, with the casing
/// we asked for, is proposed with those exact parameters" — which is the claim the suggestion UI relies on.
/// </summary>
public sealed class CoreSuggesterWorldTests
{
    private static readonly CoreIntent Marker = new() { Anchor = new Pt(15, 12, 0) };

    private static (List<CoreSuggestion> Found, Standing Standing) Detect(CoreIntent red)
    {
        var board = new TestBoard(name: "Core Detection Probe").Land(5, -10, 25, 10, 12).Core(red);
        var built = WorldBuilder.Build(board.Layout().ToJson(), board.Intent());

        // The board's world is small and bounded, so sampling it is cheaper than teaching VoxelWorld to enumerate.
        var world = new Dictionary<(int X, int Y, int Z), int>();
        for (var x = -120; x <= 120; x++)
            for (var z = -120; z <= 120; z++)
                for (var y = 0; y < 64; y++)
                {
                    var id = built.World.GetBlock(x, y, z).Id;
                    if (id != 0) world[(x, y, z)] = id;
                }
        return (CoreSuggester.Gather(world), built.Standing);
    }

    [Test]
    public async Task Every_core_the_board_placed_is_proposed_where_it_was_placed()
    {
        var (found, standing) = Detect(Marker);

        // rot_180 fans one authored marker into two cores; both must be found and neither invented.
        await Assert.That(standing.Intent.Cores!.Count).IsEqualTo(2);
        await Assert.That(found.Count).IsEqualTo(2);

        foreach (var core in standing.Intent.Cores!)
        {
            var box = standing.BoxOf(core)!.Value;
            var match = found.SingleOrDefault(suggestion => suggestion.Casing == box);
            await Assert.That(match).IsNotNull()
                .Because($"no core proposed at the casing the board built ({box}); proposed "
                         + string.Join(" | ", found.Select(f => f.Casing.ToString())));
        }
    }

    [Test]
    public async Task The_proposed_parameters_are_the_ones_the_board_asked_for()
    {
        var (found, _) = Detect(Marker);
        var core = found[0];

        // The intent's defaults: 5×5×5 casing, shell 1, a 3×3×3 lava interior, capped.
        await Assert.That((core.Casing.Width, core.Casing.Height, core.Casing.Depth)).IsEqualTo((5, 5, 5));
        await Assert.That(core.LavaBlocks).IsEqualTo(27);
        await Assert.That(core.Shell).IsEqualTo(1);
        await Assert.That(core.OpenTop).IsFalse();
    }

    [Test]
    public async Task An_open_top_core_is_proposed_as_open_top()
    {
        // The flag has to survive the round trip, because it is the difference between a goal players can see
        // into and one they must breach.
        var (found, _) = Detect(Marker with { OpenTop = true, Float = 6, Leak = 5 });

        await Assert.That(found).IsNotEmpty();
        await Assert.That(found.All(core => core.OpenTop)).IsTrue();
    }

    /// <summary><b>A thicker shell is measured, not assumed.</b> The studio's own cores are one block of wall
    /// by construction — the author states the lava and the casing follows — but a scanned map is whatever
    /// its own author built, and that is what this detector is for. So the casing is stamped straight into a
    /// world rather than asked of an intent, which cannot state one.</summary>
    [Test]
    public async Task A_thicker_shell_is_measured_not_assumed()
    {
        var built = new VoxelWorld();
        var casing = BlockCuboid.FromLast(0, 20, 0, 6, 26, 6);
        Placer.Place(built, new WorldProvenance(), ObjectiveStamper.Core(Blocks.Obsidian, size: 7, height: 7, shell: 2),
            new Placement(new Frame((3, 3)), new Height.Absolute(20)), new PieceId(PieceKinds.Core, "thick", 0));

        var world = new Dictionary<(int X, int Y, int Z), int>();
        for (var x = -4; x <= 10; x++)
        for (var z = -4; z <= 10; z++)
        for (var y = 16; y <= 30; y++)
            if (built.GetBlock(x, y, z).Id is var id and not 0) world[(x, y, z)] = id;

        var found = CoreSuggester.Gather(world);

        await Assert.That(found).IsNotEmpty();
        await Assert.That(found[0].Shell).IsEqualTo(2);
        await Assert.That((found[0].Casing.Width, found[0].Casing.Depth)).IsEqualTo((7, 7));
    }

    [Test]
    public async Task A_board_with_no_core_yields_no_proposal()
    {
        // The terrain, spawn platforms and structures a board builds must not read as a sealed lava container.
        var board = new TestBoard(name: "").Land(5, -10, 25, 10, 9)
            .Spawn(new Rectangle(5, -10, 25, 10), new Pt(15, 9, 0), 180, Side.North);
        var built = WorldBuilder.Build(board.Layout().ToJson(), board.Intent());

        var world = new Dictionary<(int X, int Y, int Z), int>();
        for (var x = -120; x <= 120; x++)
            for (var z = -120; z <= 120; z++)
                for (var y = 0; y < 64; y++)
                {
                    var id = built.World.GetBlock(x, y, z).Id;
                    if (id != 0) world[(x, y, z)] = id;
                }

        await Assert.That(CoreSuggester.Gather(world)).IsEmpty();
    }
}
