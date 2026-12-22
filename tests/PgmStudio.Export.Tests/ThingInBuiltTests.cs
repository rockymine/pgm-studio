using PgmStudio.Build.Builder;
using System.Text.Json;
using System.Text.Json.Nodes;
using PgmStudio.Intent;
using PgmStudio.Pgm.Authoring;
using PgmStudio.Build.Reading;
using PgmStudio.Vocabulary;
using PgmStudio.World;
using PgmStudio.Build.Sketch;

namespace PgmStudio.Export.Tests;

/// <summary>
/// <b>A thing drawn out of layers and a built thing do not read each other, so the world holds one inside the
/// other.</b> A layer naming a thing is laid by the rasterizer before anything is stamped, and every stamper
/// seats on the terrain's surface, which is every column's top with the things taken out. Neither half
/// asks about the other, their blocks interleave in the columns they share, and nothing declines.
///
/// <para><b>A shared column is not the fault; a shared course is.</b> A gantry over a shed and a beacon frame
/// forty courses above a monument both stand in the monument's columns, and only one of them is in its way —
/// so the read is the thing's own span against the solid run rising off the terrain.</para>
///
/// <para>Driven over the committed 2-island seed, whose spawns stand at (10, 50) and (−10, −50): a thing
/// drawn down into one of them is `SK18`, the same thing drawn clear above it is not, and neither is one out
/// over the water.</para>
/// </summary>
public sealed class ThingInBuiltTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static (string Layout, MapIntent Intent) Seed(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "tests", "fixtures", "boards", $"{name}.layout.json")))
            dir = dir.Parent;
        if (dir is null) throw new FileNotFoundException($"{name} seed not found above " + AppContext.BaseDirectory);
        var seeds = Path.Combine(dir.FullName, "tests", "fixtures", "boards");
        return (File.ReadAllText(Path.Combine(seeds, $"{name}.layout.json")),
                JsonSerializer.Deserialize<MapIntent>(File.ReadAllText(Path.Combine(seeds, $"{name}.intent.json")), Web)!);
    }

    /// <summary>The seed's layout with an eight-block envelope over (x, z) at <paramref name="floor"/> — a
    /// balloon: its own layer naming the schematic thing it draws, at an absolute floor.</summary>
    private static string WithBalloon(string layout, int x, int z, int floor)
    {
        var doc = JsonNode.Parse(layout)!.AsObject();
        doc["things"] = new JsonArray(new JsonObject { ["id"] = "balloon", ["kind"] = PieceKinds.Schematic });
        doc["layers"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "balloon",
            ["name"] = "balloon",
            ["thing"] = "balloon",
            ["base_y"] = 0,
            ["layout"] = new JsonObject
            {
                ["shapes"] = new JsonArray(new JsonObject
                {
                    ["id"] = "envelope",
                    ["type"] = "rectangle",
                    ["operation"] = "add",
                    ["min_x"] = x - 4, ["min_z"] = z - 4, ["max_x"] = x + 4, ["max_z"] = z + 4,
                    ["floor"] = floor,
                    ["height"] = 8,
                }),
            },
        });
        return doc.ToJsonString();
    }

    /// <summary>The island's terrain tops out at y8 and the spawn standing on it reaches y16, so an envelope
    /// floored at y10 holds courses the structure holds.</summary>
    [Test]
    public async Task A_thing_standing_in_a_stamped_structure_is_named()
    {
        var (layout, intent) = Seed("two-teams-one-wool");
        var built = WorldBuilder.Build(WithBalloon(layout, 10, 50, floor: 10), intent);

        var shared = built.Declines.Where(finding => finding.Rule == SketchRules.ThingInBuilt).ToList();
        await Assert.That(shared).IsNotEmpty();
        await Assert.That(shared[0].Severity).IsEqualTo(Severity.Complaint);   // the world exists, as it built
        await Assert.That(shared[0].Message).Contains("balloon");
        await Assert.That(shared[0].Subjects!).Contains("balloon");
    }

    /// <summary><b>The one this rule was getting wrong.</b> The same envelope over the same spawn, floored at
    /// y40 — clear of the y16 the structure reaches. Every column is shared and no course is, so the board is
    /// a balloon flying over a spawn and the read says nothing. Read by the column it raised one complaint per
    /// layer of the thing, every one of them about blocks tens of courses apart.</summary>
    [Test]
    public async Task A_thing_drawn_clear_above_what_it_passes_over_is_not()
    {
        var (layout, intent) = Seed("two-teams-one-wool");
        var built = WorldBuilder.Build(WithBalloon(layout, 10, 50, floor: 40), intent);

        var shared = built.Declines.Where(finding => finding.Rule == SketchRules.ThingInBuilt).ToList();
        await Assert.That(shared).IsEmpty().Because(string.Join(" | ", shared.Select(f => f.Message)));
    }

    [Test]
    public async Task A_thing_clear_of_everything_built_is_not()
    {
        // The same envelope, out past the island the spawn stands on.
        var (layout, intent) = Seed("two-teams-one-wool");
        var built = WorldBuilder.Build(WithBalloon(layout, 120, 120, floor: 30), intent);

        await Assert.That(built.Declines.Any(finding => finding.Rule == SketchRules.ThingInBuilt)).IsFalse();
    }

    /// <summary>A thing's columns are claimed as its kind under its id, so one lookup over the record finds every
    /// column of the balloon, and a render isolating schematics draws it.</summary>
    [Test]
    public async Task A_thing_claims_the_columns_it_tops_as_its_kind_under_its_id()
    {
        var (layout, intent) = Seed("two-teams-one-wool");
        var built = WorldBuilder.Build(WithBalloon(layout, 120, 120, floor: 30), intent);

        var balloon = built.Provenance.Every.Select(entry => entry.Held.Piece).Where(piece => piece.Identity == (PieceKinds.Schematic, "balloon"));
        var columns = built.Provenance.ColumnsOf(balloon).SelectMany(piece => piece.Cells).ToList();
        await Assert.That(columns.Count).IsEqualTo(2 * 8 * 8); // the eight-block envelope at both images of the board
        foreach (var (x, z) in columns)
            await Assert.That(built.Provenance.TopAt(x, z)?.Piece.Kind).IsEqualTo(PieceKinds.Schematic);
    }

    /// <summary>A goal marker has a height difference to the ground, as a cloud has, and stands over the build ceiling.</summary>
    [Test]
    public async Task A_goal_marker_stands_over_the_build_ceiling_clear_of_the_ground()
    {
        var (layout, intent) = Seed("two-teams-one-wool");
        var built = WorldBuilder.Build(layout, intent);

        var ceiling = built.Standing.MaxHeight!.Value;
        await Assert.That(PgmStudio.Measures.HeightDifference.Spans(built.Provenance, 1).Count).IsGreaterThan(0);
        await Assert.That(PgmStudio.Measures.HeightDifference.Spans(built.Provenance, 1).Values.Min(span => span.Floor)).IsEqualTo(ceiling + BuildCeiling.MarkerOver);
        await Assert.That(WorldChecks.OverCeiling(built).ToList()).IsEmpty();
    }

    /// <summary>And the seed as committed carries none, which is what makes the two above a signal rather than
    /// a property of the fixture.</summary>
    [Test]
    [Arguments("two-teams-one-wool")]
    [Arguments("four-teams-quarter-turn")]
    [Arguments("two-teams-two-wools")]
    public async Task A_seed_with_no_made_thing_on_it_says_nothing(string name)
    {
        var (layout, intent) = Seed(name);
        var built = WorldBuilder.Build(layout, intent);

        await Assert.That(built.Declines.Any(finding => finding.Rule == SketchRules.ThingInBuilt)).IsFalse();
    }
}
